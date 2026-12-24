using System.Collections.Concurrent;
using System.Data;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Canales.Models;
using July.Services.Canales.Shared.Data;
using July.Services.Canales.Shared.Extensions;
using July.Services.Canales.TestShared;
using July.Services.Comprension.Shared.Extensions;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Leads.Shared.Data;
using July.Services.Leads.Shared.Extensions;
using July.Services.Prospectos.Shared.Data;
using July.Services.Prospectos.Shared.Extensions;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using StackExchange.Redis;
using Tests.Shared.Api;
using Tests.Shared.Fixtures;
using Tests.Shared.Seguridad;

namespace July.Flujos.Tests;

/// <summary>Un evento o comando tal como pasó por el broker.</summary>
public sealed record EnElBroker(string Clave, Guid Id, string Texto)
{
    public JsonElement Cuerpo { get; } = JsonElement.Parse(Texto);
}

/// <summary>
/// Los cinco servicios del flujo 1 compuestos como sus <c>Program.cs</c>, en un proceso, con un esquema de Oracle
/// cada uno y RabbitMQ y Redis reales. MS-08 es un doble HTTP con su contrato.
/// </summary>
public sealed class Plataforma : IAsyncLifetime
{
    public const string Campana = "NAVIDAD";

    private const string Ms01 = "ms01-canales";
    private const string Ms02 = "ms02-conversacion";
    private const string Ms03 = "ms03-comprension";
    private const string Ms04 = "ms04-prospectos";
    private const string Ms05 = "ms05-leads";
    private const string Ms08 = "ms08-catalogo";
    private const string ColaEspia = "prueba.todo";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly OracleFixture _oracle = new();
    private readonly RabbitMqFixture _rabbitmq = new();
    private readonly RedisFixture _redis = new();
    private readonly List<WebApplication> _hosts = [];
    private readonly Dictionary<string, string> _cadenas = [];
    private ApiEnMemoria? _ms08;
    private IConnection? _conexion;

    /// <summary>Todo lo publicado en el broker, en orden.</summary>
    public ConcurrentQueue<EnElBroker> Broker { get; } = new();

    /// <summary>Los cuerpos que MS-03 recibió.</summary>
    public ConcurrentQueue<string> TextosAMs03 { get; } = new();

    public Registros Registros { get; } = new();

    public CifradorColumna Cifrador { get; } = Datos.Cifrador();

    public WebApplication Canales { get; private set; } = null!;

    public WebApplication Conversacion { get; private set; } = null!;

    public WebApplication Prospectos { get; private set; } = null!;

    public WebApplication Leads { get; private set; } = null!;

    public static string Url(WebApplication app) => app.Urls.First();

    /// <summary>Espera por condición, con tope.</summary>
    public static async Task EsperarAsync(Func<Task<bool>> condicion, string queFalta)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (!await condicion())
        {
            DateTime.UtcNow.Should().BeBefore(limite, queFalta);
            await Task.Delay(100);
        }
    }

    public static Task EsperarAsync(Func<bool> condicion, string queFalta) =>
        EsperarAsync(() => Task.FromResult(condicion()), queFalta);

    public static HttpClient Cliente(WebApplication host, string token)
    {
        var cliente = new HttpClient { BaseAddress = new Uri(Url(host)) };
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    public async ValueTask InitializeAsync()
    {
        await _oracle.InitializeAsync();
        await _rabbitmq.InitializeAsync();
        await _redis.InitializeAsync();
        foreach (var esquema in new[] { "ms01", "ms02", "ms04", "ms05" })
        {
            _cadenas[esquema] = await _oracle.CrearEsquemaAsync(esquema);
        }

        await EspiarAsync();
        _ms08 = await IniciarCatalogoAsync();

        var urls = new Dictionary<string, string?> { [$"services:{Ms08}:http:0"] = Url(_ms08.App) };
        var comprension = await IniciarAsync(
            Ms03,
            null,
            urls,
            builder =>
            {
                builder.AddComprension();
                ConToken(builder, "ICatalogoLineas", Ms03, Ms08);
            },
            app =>
            {
                app.Use(RegistrarTextoAsync);
                app.MapComprensionEndpoints();
            }
        );
        Prospectos = await IniciarAsync(
            Ms04,
            "ms04",
            urls,
            builder => builder.AddProspectos(),
            app => app.MapProspectosEndpoints()
        );
        await Prospectos.Services.MigrarAsync<ProspectosDbContext>();
        Leads = await IniciarAsync(Ms05, "ms05", urls, b => b.AddLeads(), app => app.MapLeadsEndpoints());
        await Leads.Services.MigrarAsync<LeadsDbContext>();
        Canales = await IniciarAsync(
            Ms01,
            "ms01",
            urls,
            builder => builder.AddCanales(),
            app =>
            {
                app.UseWebSockets();
                app.MapCanalesEndpoints();
            }
        );
        await Canales.Services.MigrarAsync<CanalesDbContext>();
        urls[$"services:{Ms03}:http:0"] = Url(comprension);
        urls[$"services:{Ms04}:http:0"] = Url(Prospectos);
        urls[$"services:{Ms05}:http:0"] = Url(Leads);
        Conversacion = await IniciarAsync(
            Ms02,
            "ms02",
            urls,
            builder =>
            {
                builder.AddConversacion();
                ConToken(builder, "IProspectos", Ms02, Ms04);
                ConToken(builder, "ILeads", Ms02, Ms05);
                ConToken(builder, "IComprension", Ms02, Ms03);
                ConToken(builder, "ICatalogoLineas", Ms02, Ms08);
            },
            app => app.MapConversacionEndpoints()
        );
        await Conversacion.Services.MigrarAsync<ConversacionDbContext>();

        await EsperarAsync(
            async () =>
                await ConConsumidorAsync($"{Ms02}.ms01.mensaje-recibido")
                && await ConConsumidorAsync($"{Ms02}.ms12.asignacion-aceptada")
                && await ConConsumidorAsync($"{Ms01}.ms01.enviar-mensaje"),
            "los consumidores no se suscribieron"
        );
        await PublicarGuionAsync();
        await using var alcance = Canales.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<CanalesDbContext>();
        contexto.Campanas.Add(Datos.Campana(Campana));
        await contexto.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var host in Enumerable.Reverse(_hosts))
        {
            await host.StopAsync();
            await host.DisposeAsync();
        }

        if (_ms08 is not null)
        {
            await _ms08.DisposeAsync();
        }

        if (_conexion is not null)
        {
            await _conexion.DisposeAsync();
        }

        await _redis.DisposeAsync();
        await _rabbitmq.DisposeAsync();
        await _oracle.DisposeAsync();
    }

    /// <summary>Como lo publicaría el servicio dueño del evento.</summary>
    public async Task PublicarAsync<T>(string clave, Guid id, T evento)
    {
        await using var canal = await _conexion!.CreateChannelAsync();
        await canal.BasicPublishAsync(
            "july.eventos",
            clave,
            mandatory: true,
            new BasicProperties { MessageId = id.ToString() },
            JsonSerializer.SerializeToUtf8Bytes(evento, Json)
        );
    }

    /// <summary>Cada fila de cada tabla de los cuatro esquemas, outbox incluido, como texto.</summary>
    public async Task<string> VolcarOracleAsync()
    {
        var volcado = new StringBuilder();
        foreach (var cadena in _cadenas.Values)
        {
            await using var conexion = new OracleConnection(cadena);
            await conexion.OpenAsync();
            var tablas = new List<string>();
            await using (var comando = new OracleCommand("SELECT table_name FROM user_tables", conexion))
            await using (var lector = await comando.ExecuteReaderAsync())
            {
                while (await lector.ReadAsync())
                {
                    tablas.Add(lector.GetString(0));
                }
            }

            foreach (var tabla in tablas)
            {
#pragma warning disable CA2100 // El nombre sale del diccionario de datos de la base de prueba.
                await using var comando = new OracleCommand($"SELECT * FROM \"{tabla}\"", conexion);
#pragma warning restore CA2100
                comando.InitialLONGFetchSize = -1;
                await using var lector = await comando.ExecuteReaderAsync();
                while (await lector.ReadAsync())
                {
                    for (var i = 0; i < lector.FieldCount; i++)
                    {
                        // Lo binario, byte a byte: un teléfono sin cifrar se vería.
                        var valor = lector.GetValue(i);
                        volcado.Append(valor is byte[] bytes ? Encoding.Latin1.GetString(bytes) : valor.ToString());
                        volcado.Append(' ');
                    }

                    volcado.AppendLine();
                }
            }
        }

        return volcado.ToString();
    }

    /// <summary>Todas las claves con sus valores (textos y streams, que es lo que usa MS-01).</summary>
    public async Task<string> VolcarRedisAsync()
    {
        var conexion = Canales.Services.GetRequiredService<IConnectionMultiplexer>();
        var db = conexion.GetDatabase();
        var volcado = new StringBuilder();
        await foreach (var clave in conexion.GetServers()[0].KeysAsync(pattern: "*"))
        {
            volcado.AppendLine(clave.ToString());
            if (await db.KeyTypeAsync(clave) == RedisType.Stream)
            {
                foreach (var entrada in await db.StreamRangeAsync(clave))
                {
                    volcado.AppendLine(string.Join(' ', entrada.Values.Select(v => v.Value.ToString())));
                }
            }
            else
            {
                volcado.AppendLine((await db.StringGetAsync(clave)).ToString());
            }
        }

        return volcado.ToString();
    }

    /// <summary>El token de servicio de la llamada (SCRUM-62 lo pondrá en el servicio).</summary>
    private static void ConToken(WebApplicationBuilder builder, string cliente, string servicio, string audiencia) =>
        builder.Services.AddHttpClient(cliente).AddHttpMessageHandler(() => new TokenServicio(servicio, audiencia));

    private static async Task<ApiEnMemoria> IniciarCatalogoAsync()
    {
        // Lo de src/Contracts/openapi/ms08-catalogo.
        var lineas = new[]
        {
            new
            {
                codigo = "MICRO",
                nombre = "Microcrédito",
                palabrasClave = new[] { "negocio" },
            },
            new
            {
                codigo = "CONSUMO",
                nombre = "Crédito de consumo",
                palabrasClave = new[] { "consumo" },
            },
        };
        return await ApiEnMemoria.IniciarAsync(
            Ms08,
            _ => { },
            app => app.MapGet("/v1/lineas-credito", () => Results.Ok(lineas)).RequireAuthorization()
        );
    }

    private async Task<WebApplication> IniciarAsync(
        string servicio,
        string? esquema,
        Dictionary<string, string?> urls,
        Action<WebApplicationBuilder> registrar,
        Action<WebApplication> mapear
    )
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Development }
        );
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(Datos.Llaves);
        builder.Configuration.AddInMemoryCollection(urls);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:rabbitmq"] = _rabbitmq.CadenaConexion,
                ["ConnectionStrings:redis"] = _redis.CadenaConexion,
                ["RabbitMq:Servicio"] = servicio,
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["Canales:IntervaloPublicacion"] = "00:00:00.200",
                ["Canales:OmitirFirmaWebhook"] = "true",
                ["JwtInterno:Autoridad"] = TokensPrueba.Emisor,
                ["JwtInterno:Audiencia"] = servicio,
            }
        );
        if (esquema is not null)
        {
            builder.Configuration[$"ConnectionStrings:{esquema}"] = _cadenas[esquema];
        }

        builder.AddServiceDefaults();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(Registros);
        registrar(builder);
        // Sin Identity Server: se validan los tokens de prueba.
        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, jwt =>
        {
            jwt.ConfigurationManager = null;
            jwt.TokenValidationParameters = TokensPrueba.Validacion(servicio);
        });
        var app = builder.Build();
        mapear(app);
        app.MapDefaultEndpoints();
        await app.StartAsync();
        _hosts.Add(app);
        return app;
    }

    private async Task RegistrarTextoAsync(HttpContext http, RequestDelegate siguiente)
    {
        http.Request.EnableBuffering();
        using var lector = new StreamReader(http.Request.Body, leaveOpen: true);
        TextosAMs03.Enqueue(await lector.ReadToEndAsync());
        http.Request.Body.Position = 0;
        await siguiente(http);
    }

    private async Task EspiarAsync()
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(_rabbitmq.CadenaConexion) };
        _conexion = await fabrica.CreateConnectionAsync();
        var canal = await _conexion.CreateChannelAsync();
        await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
        await canal.QueueDeclareAsync(ColaEspia, durable: true, exclusive: false, autoDelete: false);
        await canal.QueueBindAsync(ColaEspia, "july.eventos", "#");
        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.ReceivedAsync += (_, entrega) =>
        {
            Broker.Enqueue(
                new(
                    entrega.RoutingKey,
                    Guid.Parse(entrega.BasicProperties.MessageId!),
                    Encoding.UTF8.GetString(entrega.Body.Span)
                )
            );
            return Task.CompletedTask;
        };
        await canal.BasicConsumeAsync(ColaEspia, autoAck: true, consumidor);
    }

    private async Task<bool> ConConsumidorAsync(string cola)
    {
        try
        {
            await using var canal = await _conexion!.CreateChannelAsync();
            return (await canal.QueueDeclarePassiveAsync(cola)).ConsumerCount > 0;
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return false;
        }
    }

    private async Task PublicarGuionAsync()
    {
        using var cliente = Cliente(Conversacion, TokensPrueba.Para(RolColaborador.Administrador, Ms02));
        (TipoPlantilla Tipo, string Texto, string[] Opciones)[] guion =
        [
            (TipoPlantilla.Bienvenida, "Hola, soy July.", []),
            (TipoPlantilla.AvisoPrivacidad, "Aviso de privacidad de prueba.", []),
            (TipoPlantilla.Menu, "¿En qué te ayudo?", ["Solicitar un crédito", "Hablar con un asesor"]),
            (TipoPlantilla.MenuBasico, "Información general.", ["Horarios de atención"]),
        ];
        foreach (var (tipo, texto, opciones) in guion)
        {
            using var respuesta = await cliente.PostAsJsonAsync(
                new Uri("/v1/plantillas", UriKind.Relative),
                new
                {
                    tipo = ValorCls.De(tipo),
                    version = "v1",
                    texto,
                    opciones,
                }
            );
            respuesta.EnsureSuccessStatusCode();
        }
    }

    private sealed class TokenServicio(string servicio, string audiencia) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            request.Headers.Authorization = new("Bearer", TokensPrueba.ParaServicio(servicio, audiencia));
            return base.SendAsync(request, cancellationToken);
        }
    }
}
