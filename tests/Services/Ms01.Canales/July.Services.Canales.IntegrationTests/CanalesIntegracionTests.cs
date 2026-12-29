using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Canales.Contracts;
using July.Services.Canales.Features;
using July.Services.Canales.Features.PublicarEntrantes.V1;
using July.Services.Canales.Features.RecibirMensajeWhatsapp.V1;
using July.Services.Canales.Shared.Data;
using July.Services.Canales.Shared.Extensions;
using July.Services.Canales.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using RabbitMQ.Client;
using StackExchange.Redis;
using Tests.Shared.Fixtures;
using Tests.Shared.Seguridad;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]
[assembly: AssemblyFixture(typeof(RedisFixture))]

namespace July.Services.Canales.IntegrationTests;

/// <summary>MS-01 tal como lo compone su host, con Oracle, RabbitMQ y Redis reales.</summary>
// Comparte colección con las pruebas de los adaptadores: ambas vacían el mismo Redis.
[Collection("redis")]
public sealed class CanalesIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq, RedisFixture redis)
    : IAsyncLifetime
{
    private const string Cola = "ms01-canales.ms01.enviar-mensaje";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string? _cadena;

    private readonly CanalWhatsappEnMemoria _whatsapp = new();
    private readonly Registros _registros = new();
    private WebApplication _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private IColaEntrada Entrada => _host.Services.GetRequiredService<IColaEntrada>();

    private ISalidaWeb Web => _host.Services.GetRequiredService<ISalidaWeb>();

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms01");
        await using (var limpieza = await ConnectionMultiplexer.ConnectAsync(redis.CadenaConexion + ",allowAdmin=true"))
        {
            await limpieza.GetServers()[0].FlushAllDatabasesAsync();
        }

        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Development }
        );
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(_registros);
        builder.Configuration.AddInMemoryCollection(Datos.Llaves);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms01"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["ConnectionStrings:redis"] = redis.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms01-canales",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["RabbitMq:EsperaReintento"] = "00:00:00.100",
                ["Canales:IntervaloPublicacion"] = "00:00:00.200",
                ["Canales:OmitirFirmaWebhook"] = "true",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms01-canales",
            }
        );
        builder.AddCanales();
        builder.Services.AddSingleton<ICanalWhatsapp>(_whatsapp);
        // Sin Identity Server: se validan los tokens de prueba.
        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, jwt =>
        {
            jwt.ConfigurationManager = null;
            jwt.TokenValidationParameters = TokensPrueba.Validacion("ms01-canales");
        });
        _host = builder.Build();
        _host.UseWebSockets();
        _host.MapCanalesEndpoints();
        await _host.Services.MigrarAsync<CanalesDbContext>(Cancelacion);

        await rabbitmq.ControlarAsync(
            "set_policy",
            "--apply-to",
            "queues",
            "fallidos",
            "^ms01-canales\\.",
            "{\"dead-letter-exchange\":\"july.fallidos\"}"
        );
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.ExchangeDeclareAsync("july.fallidos", ExchangeType.Fanout, durable: true);
            await EscucharAsync(canal, "fallidos", "july.fallidos", string.Empty);
            await EscucharAsync(canal, "prueba.recibido", "july.eventos", MensajeRecibido.Clave);
            await EscucharAsync(canal, "prueba.entregado", "july.eventos", MensajeEntregado.Clave);
        });
        await _host.StartAsync(Cancelacion);
        await EsperarAsync(ConsumidorListoAsync);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        await _host.DisposeAsync();
    }

    [Fact]
    public async Task La_migracion_queda_aplicada_y_sin_cambios_de_modelo_pendientes()
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<CanalesDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task El_repositorio_solo_devuelve_campanas_vigentes_en_la_fecha()
    {
        var hoy = new DateOnly(2026, 12, 24);
        var codigo = "C" + Guid.NewGuid().ToString("N");
        var apagada = "A" + Guid.NewGuid().ToString("N");
        await GuardarAsync(Datos.Campana(codigo, inicio: hoy, fin: hoy), Datos.Campana(apagada, vigente: false));

        await using var alcance = _host.Services.CreateAsyncScope();
        var campanas = alcance.ServiceProvider.GetRequiredService<ICampanas>();

        var encontrada = await campanas.BuscarVigenteAsync(codigo, hoy, Cancelacion);
        encontrada!.Inicio.Should().Be(hoy);
        encontrada.Fin.Should().Be(hoy);
        (await campanas.BuscarVigenteAsync(codigo, hoy.AddDays(1), Cancelacion)).Should().BeNull();
        (await campanas.BuscarVigenteAsync(codigo, hoy.AddDays(-1), Cancelacion)).Should().BeNull();
        (await campanas.BuscarVigenteAsync(apagada, hoy, Cancelacion)).Should().BeNull();
        (await campanas.BuscarVigenteAsync("no-existe", hoy, Cancelacion)).Should().BeNull();
    }

    [Fact]
    public async Task La_base_rechaza_una_campana_que_termina_antes_de_empezar()
    {
        var hoy = new DateOnly(2026, 12, 24);
        var guardar = () =>
            GuardarAsync(Datos.Campana(Guid.NewGuid().ToString("N"), inicio: hoy, fin: hoy.AddDays(-1)));

        (await guardar.Should().ThrowAsync<DbUpdateException>())
            .WithInnerException<OracleException>()
            .Which.Message.Should()
            .Contain("CK_CAMPANA_FECHAS");
    }

    [Fact]
    public async Task Del_webhook_al_broker_por_el_outbox_sin_telefono_en_claro()
    {
        var codigo = "NAV" + Guid.NewGuid().ToString("N");
        await GuardarAsync(Datos.Campana(codigo));
        await using (var alcance = _host.Services.CreateAsyncScope())
        {
            var cuerpo = $$$"""
                {"entry":[{"changes":[{"value":{"messages":[{"id":"wamid.{{{codigo}}}","from":"{{{Datos.TelefonoMeta}}}","timestamp":"{{{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}}}",
                "type":"text","text":{"body":"Hola"},"referral":{"source_id":"{{{codigo}}}"}}]}}]}]}
                """;
            var resultado = await alcance
                .ServiceProvider.GetRequiredService<ICommandHandler<RecibirMensajeWhatsappComando, int>>()
                .HandleAsync(new(Encoding.UTF8.GetBytes(cuerpo), null), Cancelacion);
            resultado.Valor.Should().Be(1);
        }

        var recibido = await RecibirAsync("prueba.recibido", "campanaCodigo", codigo);

        recibido.GetProperty("id").GetGuid().Should().Be(recibido.GetProperty("idMensaje").GetGuid());
        recibido.GetProperty("canal").GetString().Should().Be("WHATSAPP");
        recibido.GetProperty("tipo").GetString().Should().Be("TEXTO");
        await EsperarColaVaciaAsync();
        var contenidos = await ContenidosAsync();
        contenidos.Should().Contain(c => c.Contains(codigo, StringComparison.Ordinal));
        string.Join(' ', contenidos).Should().NotContain("991234567");
        string.Join(' ', _registros.Lineas).Should().NotContain("991234567");
    }

    [Fact]
    public async Task Ni_el_wamid_ni_el_telefono_quedan_en_Redis_en_el_evento_ni_en_el_outbox()
    {
        // Como los reales: el wamid lleva dentro el teléfono en base64.
        var codificado = Convert.ToBase64String(Encoding.ASCII.GetBytes(Datos.TelefonoMeta));
        var wamid = "wamid." + codificado + Guid.NewGuid().ToString("N");
        var publicador = _host.Services.GetServices<IHostedService>().OfType<PublicadorEntrantesTrabajador>().Single();
        await publicador.StopAsync(Cancelacion);
        await using var alcance = _host.Services.CreateAsyncScope();
        var resultado = await alcance
            .ServiceProvider.GetRequiredService<ICommandHandler<RecibirMensajeWhatsappComando, int>>()
            .HandleAsync(new(Webhook(wamid), null), Cancelacion);
        resultado.Valor.Should().Be(1);

        var enRedis = await VolcarRedisAsync();
        await alcance
            .ServiceProvider.GetRequiredService<ICommandHandler<PublicarEntrantesComando, int>>()
            .HandleAsync(new(), Cancelacion);
        var evento = await RecibirAsync("prueba.recibido", "idExterno", Huella.De(wamid));

        enRedis.Should().Contain(Huella.De(wamid));
        var todo = string.Join(' ', [enRedis, evento.GetRawText(), .. await ContenidosAsync()]);
        todo.Should().NotContain(wamid).And.NotContain(codificado).And.NotContain("991234567");
    }

    [Fact]
    public async Task Una_entrada_ya_guardada_en_el_outbox_se_confirma_sin_duplicarse()
    {
        var id = Guid.CreateVersion7();
        var mensaje = new MensajeEnCola(
            id,
            "ya-" + id,
            TipoCanal.Web,
            null,
            "huella",
            TipoMensaje.Texto,
            "Hola",
            [],
            [],
            DateTimeOffset.UtcNow,
            null
        );
        await Entrada.EncolarAsync(mensaje, Cancelacion);
        await EsperarColaVaciaAsync();

        // Como si hubiera caído antes de confirmar: la entrada vuelve con el mismo Id.
        await Entrada.EncolarAsync(mensaje with { IdExterno = "otra-vez-" + id }, Cancelacion);
        await EsperarColaVaciaAsync();

        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<CanalesDbContext>();
        (await contexto.Outbox.CountAsync(m => m.Id == id, Cancelacion)).Should().Be(1);
    }

    [Theory]
    [InlineData(TipoCanal.Whatsapp)]
    [InlineData(TipoCanal.Web)]
    public async Task EnviarMensaje_entregado_dos_veces_envia_una_y_publica_MensajeEntregado(TipoCanal canal)
    {
        var comando = Comando(canal);
        var fin = Comando(canal) with { HuellaSesion = comando.HuellaSesion };

        await PublicarAsync(comando);
        await PublicarAsync(comando);
        await PublicarAsync(fin);
        var entregado = await RecibirAsync("prueba.entregado", "idMensaje", fin.IdMensaje.ToString());

        entregado.GetProperty("canal").GetString().Should().Be(ValorCls.De(canal));
        var enviados =
            canal == TipoCanal.Whatsapp
                ? _whatsapp.Enviados.Select(e => e.Mensaje.IdMensaje)
                : (await Web.LeerAsync(comando.HuellaSesion!, null, Cancelacion)).Select(e => e.Mensaje.IdMensaje);
        enviados.Should().Equal(comando.IdMensaje, fin.IdMensaje);
        var contenidos = await ContenidosAsync();
        contenidos.Count(c => c.Contains(comando.IdMensaje.ToString(), StringComparison.Ordinal)).Should().Be(1);
        string.Join(' ', _registros.Lineas).Should().NotContain("991234567");
    }

    [Fact]
    public async Task Un_comando_sin_destinatario_va_a_fallidos_sin_marcar_el_inbox()
    {
        var comando = Comando(TipoCanal.Web) with { HuellaSesion = null };

        await PublicarAsync(comando);

        string? fallido = null;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
                fallido = (await canal.BasicGetAsync("fallidos", autoAck: true))?.BasicProperties.MessageId
            );
            return fallido == comando.Id.ToString();
        });
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<CanalesDbContext>();
        (await contexto.Inbox.CountAsync(m => m.EventoId == comando.Id, Cancelacion)).Should().Be(0);
    }

    [Fact]
    public async Task Del_widget_y_del_webhook_al_broker_una_sola_vez_y_la_respuesta_llega_por_WebSocket()
    {
        using var cliente = new HttpClient { BaseAddress = new Uri(_host.Urls.First()) };
        var jwt = TokensPrueba.ParaServicio("gateway", "ms01-canales");
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", jwt);
        using var abierta = await cliente.PostAsJsonAsync(
            new Uri("/v1/canales/web/sesiones", UriKind.Relative),
            new { paginaOrigen = "https://coop.july.prueba" },
            Cancelacion
        );
        var token = (await abierta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion))
            .GetProperty("tokenSesion")
            .GetString()!;
        var huella = Huella.De(token);
        var wamid = "wamid." + Guid.NewGuid().ToString("N");
        cliente.DefaultRequestHeaders.Add("X-Token-Sesion", token);

        async Task<HttpStatusCode> WebAsync(string id)
        {
            using var r = await cliente.PostAsJsonAsync(
                new Uri("/v1/canales/web/mensajes", UriKind.Relative),
                new { idExterno = id, contenido = "Hola" },
                Cancelacion
            );
            return r.StatusCode;
        }

        async Task<HttpStatusCode> WebhookAsync(string id)
        {
            using var contenido = new StringContent(
                $$$"""{"entry":[{"changes":[{"value":{"messages":[{"id":"{{{id}}}","from":"{{{Datos.TelefonoMeta}}}","timestamp":"{{{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}}}","type":"text","text":{"body":"Hola"}}]}}]}]}""",
                Encoding.UTF8,
                "application/json"
            );
            using var r = await cliente.PostAsync(
                new Uri("/v1/canales/whatsapp/webhook", UriKind.Relative),
                contenido,
                Cancelacion
            );
            return r.StatusCode;
        }

        (await WebAsync("m1")).Should().Be(HttpStatusCode.Accepted);
        (await WebAsync("m1")).Should().Be(HttpStatusCode.Accepted);
        (await WebhookAsync(wamid)).Should().Be(HttpStatusCode.OK);
        (await WebhookAsync(wamid)).Should().Be(HttpStatusCode.OK);
        (await WebAsync("fin")).Should().Be(HttpStatusCode.Accepted);

        var recibidos = new List<string>();
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync("prueba.recibido", autoAck: true) is { } m)
                {
                    recibidos.Add(JsonElement.Parse(m.Body.Span).GetProperty("idExterno").GetString()!);
                }
            });
            return recibidos.Contains($"{huella}:fin");
        });
        recibidos.Count(i => i == $"{huella}:m1").Should().Be(1);
        recibidos.Count(i => i == Huella.De(wamid)).Should().Be(1);

        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", "Bearer " + jwt);
        var destino = new UriBuilder(cliente.BaseAddress) { Scheme = "ws", Path = "/v1/canales/web/conexion" };
        await socket.ConnectAsync(destino.Uri, Cancelacion);
        await socket.SendAsync(
            JsonSerializer.SerializeToUtf8Bytes(new { tokenSesion = token }),
            WebSocketMessageType.Text,
            true,
            Cancelacion
        );
        var comando = Comando(TipoCanal.Web) with { HuellaSesion = huella };
        await PublicarAsync(comando);

        var bufer = new byte[8192];
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
        plazo.CancelAfter(TimeSpan.FromSeconds(30));
        var parte = await socket.ReceiveAsync(bufer, plazo.Token);
        JsonElement
            .Parse(bufer.AsSpan(0, parte.Count))
            .GetProperty("mensaje")
            .GetProperty("idMensaje")
            .GetGuid()
            .Should()
            .Be(comando.IdMensaje);
        await RecibirAsync("prueba.entregado", "idMensaje", comando.IdMensaje.ToString());
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, plazo.Token);
        string.Join(' ', _registros.Lineas).Should().NotContain("991234567").And.NotContain(token);
    }

    private static async Task EsperarAsync(Func<Task<bool>> condicion)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (!await condicion())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "la condición esperada no se cumplió a tiempo");
            await Task.Delay(100, Cancelacion);
        }
    }

    private static byte[] Webhook(string wamid) =>
        Encoding.UTF8.GetBytes(
            $$$"""{"entry":[{"changes":[{"value":{"messages":[{"id":"{{{wamid}}}","from":"{{{Datos.TelefonoMeta}}}","timestamp":"{{{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}}}","type":"text","text":{"body":"Hola"}}]}}]}]}"""
        );

    private static async Task EscucharAsync(IChannel canal, string cola, string exchange, string clave)
    {
        await canal.QueueDeclareAsync(cola, durable: true, exclusive: false, autoDelete: false);
        await canal.QueueBindAsync(cola, exchange, clave);
    }

    private static EnviarMensaje Comando(TipoCanal canal) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            canal,
            canal == TipoCanal.Whatsapp ? Convert.ToBase64String(Datos.Cifrador().Cifrar(Datos.Telefono)) : null,
            canal == TipoCanal.Web ? "huella-" + Guid.NewGuid().ToString("N") : null,
            TipoMensaje.Texto,
            "Hola",
            [],
            []
        );

    /// <summary>Saca mensajes hasta el que se pide (las pruebas anteriores dejan otros).</summary>
    private async Task<JsonElement> RecibirAsync(string cola, string campo, string valor)
    {
        JsonElement recibido = default;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync(cola, autoAck: true) is { } mensaje)
                {
                    var evento = JsonElement.Parse(mensaje.Body.Span);
                    if (evento.GetProperty(campo).GetString() == valor)
                    {
                        recibido = evento;
                        break;
                    }
                }
            });
            return recibido.ValueKind == JsonValueKind.Object;
        });
        return recibido;
    }

    private Task PublicarAsync(EnviarMensaje comando) =>
        ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                EnviarMensaje.Clave,
                mandatory: true,
                new BasicProperties { MessageId = comando.Id.ToString() },
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(comando, Json)),
                Cancelacion
            )
        );

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    private async Task<bool> ConsumidorListoAsync()
    {
        var consumidores = 0u;
        try
        {
            await ConCanalAsync(async canal =>
                consumidores = (await canal.QueueDeclarePassiveAsync(Cola)).ConsumerCount
            );
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return false;
        }

        return consumidores > 0;
    }

    private async Task GuardarAsync(params Models.Campana[] campanas)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<CanalesDbContext>();
        contexto.Campanas.AddRange(campanas);
        await contexto.SaveChangesAsync(Cancelacion);
    }

    private Task EsperarColaVaciaAsync() =>
        EsperarAsync(async () => await Entrada.ContarPendientesAsync(Cancelacion) == 0);

    /// <summary>Todas las claves con sus valores (textos y streams, que es lo que usa MS-01).</summary>
    private async Task<string> VolcarRedisAsync()
    {
        var conexion = _host.Services.GetRequiredService<IConnectionMultiplexer>();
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

    private async Task<List<string>> ContenidosAsync()
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<CanalesDbContext>();
        return await contexto.Outbox.Select(m => m.Contenido).ToListAsync(Cancelacion);
    }
}
