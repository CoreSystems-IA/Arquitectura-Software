using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.BuildingBlocks.Security.Jwt;
using July.Panel.Bff.Shared;
using July.Services.Agenda.Shared.Data;
using July.Services.Agenda.Shared.Extensions;
using July.Services.Asignacion.Shared.Data;
using July.Services.Asignacion.Shared.Extensions;
using July.Services.Auditoria.Shared.Data;
using July.Services.Auditoria.Shared.Extensions;
using July.Services.Canales.Models;
using July.Services.Canales.Shared.Data;
using July.Services.Canales.Shared.Extensions;
using July.Services.Canales.TestShared;
using July.Services.Catalogo.Shared.Data;
using July.Services.Catalogo.Shared.Extensions;
using July.Services.Comprension.Shared.Extensions;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Entrega.Shared.Data;
using July.Services.Entrega.Shared.Extensions;
using July.Services.Leads.Shared.Data;
using July.Services.Leads.Shared.Extensions;
using July.Services.Notificaciones.Shared.Data;
using July.Services.Notificaciones.Shared.Extensions;
using July.Services.Precalificaciones.Shared.Data;
using July.Services.Precalificaciones.Shared.Extensions;
using July.Services.Prospectos.Shared.Data;
using July.Services.Prospectos.Shared.Extensions;
using July.Services.Shared.Enumeraciones;
using July.Services.Simulaciones.Shared.Data;
using July.Services.Simulaciones.Shared.Extensions;
using July.Services.Solicitudes.Shared.Data;
using July.Services.Solicitudes.Shared.Extensions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using Quartz;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using StackExchange.Redis;
using Tests.Shared.Fixtures;
using Tests.Shared.Seguridad;

namespace July.Flujos.Tests;

/// <summary>Un evento o comando tal como pasó por el broker.</summary>
public sealed record EnElBroker(string Clave, Guid Id, string Texto)
{
    public JsonElement Cuerpo { get; } = JsonElement.Parse(Texto);
}

/// <summary>Los flujos comparten la plataforma: un solo Oracle para las dos clases, y en serie.</summary>
[CollectionDefinition(Nombre)]
public sealed class ColeccionPlataforma : ICollectionFixture<Plataforma>
{
    public const string Nombre = "plataforma";
}

/// <summary>
/// MS-01 a MS-14 y el BFF del panel, compuestos como sus <c>Program.cs</c>, en un proceso, con un esquema de Oracle cada uno (MS-03 no
/// guarda nada, ni el BFF) y RabbitMQ y Redis reales. Los datos de partida se publican por las API de cada servicio.
/// </summary>
public sealed class Plataforma : IAsyncLifetime
{
    public const string Campana = "NAVIDAD";
    public const string Recordatorio = "Te recordamos tu cita";
    public const string Reactivacion = "¿Sigues interesado,";

    private const string Ms01 = "ms01-canales";
    private const string Ms02 = "ms02-conversacion";
    private const string Ms03 = "ms03-comprension";
    private const string Ms04 = "ms04-prospectos";
    private const string Ms05 = "ms05-leads";
    private const string Ms06 = "ms06-solicitud";
    private const string Ms07 = "ms07-simulacion";
    private const string Ms08 = "ms08-catalogo";
    private const string Ms09 = "ms09-precalificacion";
    private const string Ms10 = "ms10-agenda";
    private const string Ms11 = "ms11-entrega";
    private const string Ms12 = "ms12-asignacion";
    private const string Ms13 = "ms13-notificaciones";
    private const string Ms14 = "ms14-auditoria";
    private const string Bff = "bff-panel";
    private const string ColaEspia = "prueba.todo";

    /// <summary>El token de un colaborador vale en el BFF y en cada servicio que este llama (WSO2 lo emitirá así).</summary>
    private static readonly string[] Audiencias = [Bff, Ms02, Ms05, Ms06, Ms08, Ms09, Ms10, Ms11, Ms12, Ms13, Ms14];

    private static readonly string[] OpcionesDeCita = ["Confirmo", "Cambiar la cita"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly OracleFixture _oracle = new();
    private readonly RabbitMqFixture _rabbitmq = new();
    private readonly RedisFixture _redis = new();
    private readonly List<WebApplication> _hosts = [];
    private readonly Dictionary<string, string> _cadenas = [];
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

    public WebApplication Solicitud { get; private set; } = null!;

    public WebApplication Simulacion { get; private set; } = null!;

    public WebApplication Catalogo { get; private set; } = null!;

    public WebApplication Precalificacion { get; private set; } = null!;

    public WebApplication Agenda { get; private set; } = null!;

    public WebApplication Entrega { get; private set; } = null!;

    public WebApplication Asignacion { get; private set; } = null!;

    public WebApplication Notificaciones { get; private set; } = null!;

    public WebApplication Auditoria { get; private set; } = null!;

    public WebApplication Panel { get; private set; } = null!;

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

    /// <summary>Un colaborador en el panel: todo lo que hace pasa por el BFF.</summary>
    public HttpClient Colaborador(RolColaborador rol, Guid? sujeto = null, string? agencia = null) =>
        Cliente(Panel, TokensPrueba.ParaAudiencias(rol, Audiencias, sujeto?.ToString(), agencia));

    public async ValueTask InitializeAsync()
    {
        await _oracle.InitializeAsync();
        await _rabbitmq.InitializeAsync();
        await _redis.InitializeAsync();
        foreach (
            var esquema in new[]
            {
                "ms01",
                "ms02",
                "ms04",
                "ms05",
                "ms06",
                "ms07",
                "ms08",
                "ms09",
                "ms10",
                "ms11",
                "ms12",
                "ms13",
                "ms14",
            }
        )
        {
            _cadenas[esquema] = await _oracle.CrearEsquemaAsync(esquema);
        }

        await EspiarAsync();
        var urls = new Dictionary<string, string?>();
        // Primero los que escuchan todo, para que la bitácora no se pierda nada.
        Auditoria = await IniciarAsync(Ms14, "ms14", urls, b => b.AddAuditoria(), app => app.MapAuditoriaEndpoints());
        await Auditoria.Services.MigrarAsync<AuditoriaDbContext>();
        urls[$"services:{Ms14}:http:0"] = Url(Auditoria);
        Notificaciones = await IniciarAsync(
            Ms13,
            "ms13",
            urls,
            b => b.AddNotificaciones().AddNotificacionesTrabajos(),
            app => app.MapNotificacionesEndpoints()
        );
        await Notificaciones.Services.MigrarAsync<NotificacionesDbContext>();
        urls[$"services:{Ms13}:http:0"] = Url(Notificaciones);
        Catalogo = await IniciarAsync(Ms08, "ms08", urls, b => b.AddCatalogo(), app => app.MapCatalogoEndpoints());
        await Catalogo.Services.MigrarAsync<CatalogoDbContext>();
        urls[$"services:{Ms08}:http:0"] = Url(Catalogo);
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
        urls[$"services:{Ms04}:http:0"] = Url(Prospectos);
        Leads = await IniciarAsync(
            Ms05,
            "ms05",
            urls,
            builder =>
            {
                builder.AddLeads();
                ConToken(builder, "ICatalogoLineas", Ms05, Ms08);
            },
            app => app.MapLeadsEndpoints()
        );
        await Leads.Services.MigrarAsync<LeadsDbContext>();
        Simulacion = await IniciarAsync(
            Ms07,
            "ms07",
            urls,
            builder =>
            {
                builder.AddSimulacion();
                ConToken(builder, "ICatalogoLineas", Ms07, Ms08);
            },
            app => app.MapSimulacionEndpoints()
        );
        await Simulacion.Services.MigrarAsync<SimulacionDbContext>();
        urls[$"services:{Ms07}:http:0"] = Url(Simulacion);
        Solicitud = await IniciarAsync(
            Ms06,
            "ms06",
            urls,
            builder =>
            {
                builder.AddSolicitud();
                ConToken(builder, "IProspectos", Ms06, Ms04);
                ConToken(builder, "ICatalogoLineas", Ms06, Ms08);
                ConToken(builder, "ISimulaciones", Ms06, Ms07);
            },
            app => app.MapSolicitudEndpoints()
        );
        await Solicitud.Services.MigrarAsync<SolicitudDbContext>();
        urls[$"services:{Ms06}:http:0"] = Url(Solicitud);
        Precalificacion = await IniciarAsync(
            Ms09,
            "ms09",
            urls,
            builder =>
            {
                builder.AddPrecalificacion();
                ConToken(builder, "ISolicitudes", Ms09, Ms06);
                ConToken(builder, "ISimulaciones", Ms09, Ms07);
                ConToken(builder, "IProspectos", Ms09, Ms04);
            },
            app => app.MapPrecalificacionEndpoints()
        );
        await Precalificacion.Services.MigrarAsync<PrecalificacionDbContext>();
        Agenda = await IniciarAsync(
            Ms10,
            "ms10",
            urls,
            b => b.AddAgenda().AddAgendaTrabajos(),
            app => app.MapAgendaEndpoints()
        );
        await Agenda.Services.MigrarAsync<AgendaDbContext>();
        urls[$"services:{Ms05}:http:0"] = Url(Leads);
        Entrega = await IniciarAsync(
            Ms11,
            "ms11",
            urls,
            builder =>
            {
                builder.AddEntrega().AddEntregaTrabajos();
                ConToken(builder, "IProspectos", Ms11, Ms04);
                ConToken(builder, "ILeads", Ms11, Ms05);
                ConToken(builder, "ISolicitudes", Ms11, Ms06);
                ConToken(builder, "ISimulaciones", Ms11, Ms07);
            },
            app => app.MapEntregaEndpoints()
        );
        await Entrega.Services.MigrarAsync<EntregaDbContext>();
        urls[$"services:{Ms11}:http:0"] = Url(Entrega);
        Asignacion = await IniciarAsync(
            Ms12,
            "ms12",
            urls,
            builder =>
            {
                builder.AddAsignacion().AddAsignacionTrabajos();
                ConToken(builder, "ICriteriosPrioridad", Ms12, Ms11);
            },
            app => app.MapAsignacionEndpoints()
        );
        await Asignacion.Services.MigrarAsync<AsignacionDbContext>();
        urls[$"services:{Ms12}:http:0"] = Url(Asignacion);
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
        urls[$"services:{Ms05}:http:0"] = Url(Leads);
        urls[$"services:{Ms09}:http:0"] = Url(Precalificacion);
        urls[$"services:{Ms10}:http:0"] = Url(Agenda);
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
                ConToken(builder, "ISolicitudes", Ms02, Ms06);
                ConToken(builder, "ISimulaciones", Ms02, Ms07);
                ConToken(builder, "IPrecalificaciones", Ms02, Ms09);
                ConToken(builder, "IAgenda", Ms02, Ms10);
            },
            app => app.MapConversacionEndpoints()
        );
        await Conversacion.Services.MigrarAsync<ConversacionDbContext>();

        urls[$"services:{Ms02}:http:0"] = Url(Conversacion);
        urls[$"services:{Ms06}:http:0"] = Url(Solicitud);
        urls[$"services:{Ms08}:http:0"] = Url(Catalogo);
        Panel = await IniciarAsync(
            Bff,
            null,
            urls,
            builder =>
            {
                builder.AddPanel();
                builder.Services.AddJulyJwtInterno(builder.Configuration);
                builder.AddPanelEventos();
            },
            app => app.MapPanelEndpoints()
        );

        await EsperarConsumidoresAsync();
        await PublicarGuionAsync();
        await PublicarCatalogoAsync();
        await PublicarReglaAsync();
        await PublicarSeguimientoAsync();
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

    /// <summary>La agencia la publica el Administrador y sus horarios, su propio personal.</summary>
    public async Task PublicarAgenciaAsync(string codigo, string nombre, params DateTimeOffset[] horarios)
    {
        using var administrador = Colaborador(RolColaborador.Administrador);
        using var alta = await administrador.PutAsJsonAsync(
            new Uri($"/v1/panel/agencias/{codigo}", UriKind.Relative),
            new { nombre, activa = true }
        );
        alta.EnsureSuccessStatusCode();
        using var personal = Colaborador(RolColaborador.Agencia, agencia: codigo);
        using var publicados = await personal.PostAsJsonAsync(
            new Uri($"/v1/panel/agencias/{codigo}/horarios", UriKind.Relative),
            new
            {
                horarios = horarios.Select(h => h.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)),
            }
        );
        publicados.EnsureSuccessStatusCode();
    }

    /// <summary>Cada fila de cada tabla de todos los esquemas, outbox incluido, como texto.</summary>
    public async Task<string> VolcarOracleAsync()
    {
        var volcado = new StringBuilder();
        foreach (var esquema in _cadenas.Keys)
        {
            volcado.Append(await VolcarEsquemaAsync(esquema));
        }

        return volcado.ToString();
    }

    public async Task<string> VolcarEsquemaAsync(string esquema)
    {
        var volcado = new StringBuilder();
        {
            var cadena = _cadenas[esquema];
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
                // El CRM caído se da por agotado en segundos.
                ["Crm:MaxIntentos"] = "2",
                ["Crm:EsperaInicial"] = "00:00:01",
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
        // Varios hosts en un proceso: sin nombre propio, Quartz les daría el mismo planificador.
        builder.Services.AddQuartz(q => q.SchedulerName = servicio);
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

    /// <summary>
    /// Cada consumidor de cada host, por su cola <c>{servicio}.{clave}</c>: así uno nuevo no se queda sin esperar.
    /// El del BFF usa una cola sin nombre fijo y se suscribe al arrancar.
    /// </summary>
    private async Task EsperarConsumidoresAsync()
    {
        var colas =
            from host in _hosts
            from consumidor in host.Services.GetServices<IHostedService>()
            where EsConsumidor(consumidor.GetType())
            let servicio = host.Configuration["RabbitMq:Servicio"]
            let clave = consumidor
                .GetType()
                .GetProperty("ClaveEnrutamiento", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(consumidor)
            select $"{servicio}.{clave}";
        foreach (var cola in colas)
        {
            await EsperarAsync(() => ConConsumidorAsync(cola), $"no se suscribió {cola}");
        }

        static bool EsConsumidor(Type? tipo) =>
            tipo is not null
            && (
                (tipo.IsGenericType && tipo.GetGenericTypeDefinition() == typeof(IdempotentConsumer<,>))
                || EsConsumidor(tipo.BaseType)
            );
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
            (TipoPlantilla.Retoma, "Tu solicitud quedó a medias. ¿Seguimos?", ["Continuar"]),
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
                    // Solo lo exige la de retoma (CU-09: fuera de la ventana de WhatsApp).
                    plantillaProveedor = tipo == TipoPlantilla.Retoma ? "retoma_prueba" : null,
                }
            );
            respuesta.EnsureSuccessStatusCode();
        }
    }

    /// <summary>
    /// La tasa la propone el Administrador y la aprueba Productos (MS-02); la línea la publica Productos (MS-08) cuando
    /// ya le llegó la tasa.
    /// </summary>
    private async Task PublicarCatalogoAsync()
    {
        using var administrador = Cliente(Conversacion, TokensPrueba.Para(RolColaborador.Administrador, Ms02));
        using var aprobador = Cliente(Conversacion, TokensPrueba.Para(RolColaborador.ProductosCredito, Ms02));
        using var productos = Cliente(Catalogo, TokensPrueba.Para(RolColaborador.ProductosCredito, Ms08));
        (string Codigo, string Nombre, string Palabra, string Tasa)[] lineas =
        [
            ("CONSUMO", "Crédito de consumo", "consumo", "16"),
            ("MICRO", "Microcrédito", "negocio", "18"),
        ];
        foreach (var (codigo, nombre, palabra, tasa) in lineas)
        {
            var idParametro = Guid.NewGuid();
            using var propuesta = await administrador.PostAsJsonAsync(
                new Uri("/v1/parametros", UriKind.Relative),
                new
                {
                    idParametro,
                    clave = $"tasa{codigo}",
                    valor = tasa,
                }
            );
            propuesta.EnsureSuccessStatusCode();
            using var aprobacion = await aprobador.PostAsync(
                new Uri($"/v1/parametros/{idParametro}/aprobacion", UriKind.Relative),
                null
            );
            aprobacion.EnsureSuccessStatusCode();
            var linea = new
            {
                idLineaVersion = Guid.NewGuid(),
                codigo,
                nombre,
                montoMinimo = 500,
                montoMaximo = 20000,
                plazos = new[] { 6, 12, 24, 36, 48 },
                palabrasClave = new[] { palabra },
                requisitos = new[] { "Cédula", "Rol de pagos o RUC" },
                requisitosAfiliacion = new[] { "Solicitud de afiliación" },
                seguroTasaMensual = 0,
                cargosFijos = 0,
            };
            await EsperarAsync(
                async () =>
                {
                    using var publicada = await productos.PostAsJsonAsync(
                        new Uri("/v1/lineas-credito", UriKind.Relative),
                        linea
                    );
                    if (publicada.StatusCode == HttpStatusCode.Conflict)
                    {
                        return false;
                    }

                    publicada.EnsureSuccessStatusCode();
                    return true;
                },
                $"la tasa de {codigo} no llegó a MS-08"
            );
        }
    }

    private async Task PublicarReglaAsync()
    {
        using var comite = Cliente(Precalificacion, TokensPrueba.Para(RolColaborador.ComiteCredito, Ms09));
        using var regla = await comite.PostAsJsonAsync(
            new Uri("/v1/reglas-precalificacion", UriKind.Relative),
            new
            {
                idRegla = Guid.NewGuid(),
                porcentajeMaximoCuota = 0.4m,
                edadMinima = 18,
                edadMaxima = 75,
                umbralRevision = 0.8m,
            }
        );
        regla.EnsureSuccessStatusCode();
    }

    /// <summary>Reglas del jefe comercial y plantillas de seguimiento, por el panel.</summary>
    private async Task PublicarSeguimientoAsync()
    {
        using var jefe = Colaborador(RolColaborador.JefeComercial);
        using var administrador = Colaborador(RolColaborador.Administrador);
        await PublicarAsync(
            jefe,
            "reglas-prioridad",
            new
            {
                idRegla = Guid.NewGuid(),
                parametros = new Dictionary<string, string>
                {
                    ["caliente"] = "APTO+CITA",
                    ["tibio"] = "APTO,A_REVISAR",
                    ["maxReactivaciones"] = "1",
                },
            }
        );
        await PublicarAsync(
            jefe,
            "reglas-enrutamiento",
            new
            {
                idRegla = Guid.NewGuid(),
                parametros = new Dictionary<string, string> { ["cargaMaxima"] = "100", ["plazoAtencion"] = "60" },
            }
        );
        (TipoPlantilla Tipo, string Texto)[] plantillas =
        [
            (TipoPlantilla.Recordatorio, Recordatorio + " {fechaCita} en {agencia}, {nombre}."),
            (TipoPlantilla.Reactivacion, Reactivacion + " {nombre}, tu cita es el {fechaCita}."),
        ];
        foreach (var (tipo, texto) in plantillas)
        {
            await PublicarAsync(
                administrador,
                "plantillas",
                new
                {
                    tipo = ValorCls.De(tipo),
                    version = "v1",
                    texto,
                    opciones = OpcionesDeCita,
                    plantillaProveedor = $"{tipo}_prueba",
                }
            );
        }

        static async Task PublicarAsync(HttpClient cliente, string ruta, object cuerpo)
        {
            using var respuesta = await cliente.PostAsJsonAsync(new Uri($"/v1/panel/{ruta}", UriKind.Relative), cuerpo);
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
