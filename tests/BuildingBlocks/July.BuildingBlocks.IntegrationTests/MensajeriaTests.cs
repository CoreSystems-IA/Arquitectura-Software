using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Tests.Shared.Fixtures;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.BuildingBlocks.IntegrationTests;

/// <summary>Outbox, inbox, publicador y consumidor con Oracle y RabbitMQ reales.</summary>
public sealed class MensajeriaTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static string? _cadena;

    private readonly ConcurrentQueue<string> _recibidos = new();
    private readonly ConcurrentQueue<string> _intentos = new();
    private readonly ConcurrentQueue<string> _registro = new();
    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var nueva = _cadena is null;
        _cadena ??= await oracle.CrearEsquemaAsync("bloques");

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:bloques"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "bloques",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["RabbitMq:EsperaReintento"] = "00:00:00.100",
                ["RabbitMq:EsperaReconexion"] = "00:00:00.200",
            }
        );
        builder.Services.AddJulyOracle<ContextoPrueba>(builder.Configuration, "bloques");
        builder.Services.AddJulyMensajeria<ContextoPrueba>(builder.Configuration);
        AgregarConsumidor(builder.Services);
        _host = builder.Build();

        await using (var alcance = _host.Services.CreateAsyncScope())
        {
            var contexto = alcance.ServiceProvider.GetRequiredService<ContextoPrueba>();
            if (nueva)
            {
                await contexto.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(Cancelacion);
            }

            await contexto.Outbox.ExecuteDeleteAsync(Cancelacion);
        }

        await rabbitmq.ControlarAsync(
            "set_policy",
            "--apply-to",
            "queues",
            "fallidos",
            "^bloques\\.",
            "{\"dead-letter-exchange\":\"bloques.fallidos\"}"
        );
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("bloques.fallidos", ExchangeType.Fanout, durable: true);
            await canal.QueueDeclareAsync("fallidos", durable: true, exclusive: false, autoDelete: false);
            await canal.QueueBindAsync("fallidos", "bloques.fallidos", string.Empty);
        });
        await _host.StartAsync(Cancelacion);
        await EsperarAsync(ConsumidorListoAsync);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task El_evento_del_outbox_llega_al_consumidor()
    {
        var evento = new EventoPrueba("uno");

        await PublicarAsync(evento);

        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("uno")));
        await EsperarAsync(async () =>
            await ConsultarAsync(c => c.Outbox.AnyAsync(m => m.Id == evento.Id && m.PublicadoEn != null, Cancelacion))
        );
        (await ConsultarAsync(c => c.Inbox.CountAsync(m => m.EventoId == evento.Id, Cancelacion))).Should().Be(1);
    }

    [Fact]
    public async Task El_mismo_evento_entregado_dos_veces_se_procesa_una()
    {
        var evento = new EventoPrueba("repetido");
        await PublicarAsync(evento);
        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("repetido")));

        // Se vuelve a publicar la misma fila; el evento «fin» confirma que la repetición ya se consumió.
        await ConsultarAsync(c =>
            c.Outbox.Where(m => m.Id == evento.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.PublicadoEn, (DateTimeOffset?)null), Cancelacion)
        );
        await PublicarAsync(new EventoPrueba("fin"));
        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("fin")));

        _recibidos.Count(t => t == "repetido").Should().Be(1);
    }

    [Fact]
    public async Task Un_consumidor_que_falla_no_marca_el_inbox_y_manda_el_mensaje_a_fallidos()
    {
        var evento = new EventoPrueba("falla");

        await PublicarAsync(evento);

        await EsperarFallidoAsync(evento.Id.ToString());
        _intentos.Count(t => t == "falla").Should().Be(3);
        (await ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == evento.Id, Cancelacion))).Should().BeFalse();
    }

    [Fact]
    public async Task Al_agotar_los_intentos_se_avisa_una_vez_y_lo_que_publica_se_guarda()
    {
        var evento = new EventoPrueba("falla avisando");

        await PublicarAsync(evento);

        await EsperarFallidoAsync(evento.Id.ToString());
        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("aviso de falla avisando")));
        _intentos.Count(t => t == "agotado: falla avisando").Should().Be(1);
    }

    [Fact]
    public async Task Si_el_aviso_falla_se_registra_y_el_mensaje_va_igual_a_fallidos()
    {
        var evento = new EventoPrueba("falla hasta el aviso");

        await PublicarAsync(evento);

        await EsperarFallidoAsync(evento.Id.ToString());
        _intentos.Count(t => t == "agotado: falla hasta el aviso").Should().Be(3);
        // Dos reintentos y el fallo final, al consumir y al avisar.
        _registro.Count(m => m.Contains(evento.Id.ToString(), StringComparison.Ordinal)).Should().Be(6);
    }

    [Fact]
    public async Task Si_el_aviso_falla_una_vez_se_reintenta_y_se_guarda_una_sola_vez()
    {
        var evento = new EventoPrueba("falla y el aviso tropieza");

        await PublicarAsync(evento);

        await EsperarFallidoAsync(evento.Id.ToString());
        await PublicarAsync(new EventoPrueba("fin del aviso"));
        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("fin del aviso")));
        _intentos.Count(t => t == $"agotado: {evento.Texto}").Should().Be(2);
        _recibidos.Count(t => t == $"aviso de {evento.Texto}").Should().Be(1);
    }

    [Fact]
    public async Task Un_fallo_pasajero_se_recupera_al_segundo_intento_y_se_procesa_una_vez()
    {
        var evento = new EventoPrueba("pasajero");

        await PublicarAsync(evento);

        await EsperarAsync(async () =>
            await ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == evento.Id, Cancelacion))
        );
        _intentos.Count(t => t == "pasajero").Should().Be(2);
        _recibidos.Count(t => t == "pasajero").Should().Be(1);
    }

    [Theory]
    [InlineData("{ esto no es JSON")]
    [InlineData("null")]
    public async Task Un_JSON_ilegible_o_vacio_va_a_fallidos_sin_reintentar(string cuerpo)
    {
        var id = Guid.NewGuid().ToString();

        await ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                "prueba.evento",
                mandatory: true,
                new BasicProperties { MessageId = id },
                Encoding.UTF8.GetBytes(cuerpo),
                Cancelacion
            )
        );

        await EsperarFallidoAsync(id);
        // Ni se procesa ni se llama a AlAgotarAsync.
        _intentos.Should().BeEmpty();
        _registro.Count(m => m.Contains(id, StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public async Task Si_el_broker_cierra_la_conexion_el_consumidor_vuelve_a_suscribirse()
    {
        await rabbitmq.ControlarAsync("close_all_connections", "prueba");

        await EsperarAsync(ConsumidorListoAsync);
        await PublicarAsync(new EventoPrueba("tras el corte"));
        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("tras el corte")));
    }

    [Fact]
    public async Task Sin_RabbitMQ_al_arrancar_el_host_sigue_vivo_y_consume_cuando_aparece()
    {
        // Un puerto sin nadie escuchando hace de broker caído; luego se reenvía al contenedor.
        var escucha = new TcpListener(IPAddress.Loopback, 0);
        escucha.Start();
        var puerto = ((IPEndPoint)escucha.LocalEndpoint).Port;
        escucha.Stop();
        var destino = new Uri(rabbitmq.CadenaConexion);
        var caido = new UriBuilder(destino) { Host = "127.0.0.1", Port = puerto }.Uri;

        // El host de la clase comparte la cola: se detiene para que el evento solo lo pueda tomar este.
        await _host.StopAsync(Cancelacion);
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddConfiguration(_host.Services.GetRequiredService<IConfiguration>());
        builder.Configuration["ConnectionStrings:rabbitmq"] = caido.ToString();
        builder.Services.AddJulyOracle<ContextoPrueba>(builder.Configuration, "bloques");
        builder.Services.AddJulyMensajeria<ContextoPrueba>(builder.Configuration);
        AgregarConsumidor(builder.Services);
        using var host = builder.Build();
        await host.StartAsync(Cancelacion);
        await Task.Delay(TimeSpan.FromSeconds(1), Cancelacion);
        host.Services.GetRequiredService<IHostApplicationLifetime>()
            .ApplicationStopping.IsCancellationRequested.Should()
            .BeFalse();

        using var fin = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
        var reenvio = new TcpListener(IPAddress.Loopback, puerto);
        reenvio.Start();
        var tarea = ReenviarAsync(reenvio, destino, fin.Token);
        await EsperarAsync(ConsumidorListoAsync);
        await ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                "prueba.evento",
                Encoding.UTF8.GetBytes(
                    JsonSerializer.Serialize(new EventoPrueba("al volver"), JsonSerializerOptions.Web)
                ),
                Cancelacion
            )
        );
        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("al volver")));

        await host.StopAsync(Cancelacion);
        await fin.CancelAsync();
        reenvio.Stop();
        await tarea;
    }

    [Fact]
    public async Task Una_publicacion_que_falla_suma_un_intento_y_conserva_el_orden()
    {
        // Una cola que rechaza todo hace que el broker no confirme la publicación.
        await ConCanalAsync(async canal =>
        {
            await canal.QueueDeclareAsync(
                "llena",
                durable: true,
                exclusive: false,
                autoDelete: false,
                new Dictionary<string, object?> { ["x-max-length"] = 0, ["x-overflow"] = "reject-publish" }
            );
            await canal.QueueBindAsync("llena", "july.eventos", "prueba.evento");
        });
        var primero = new EventoPrueba("primero");
        var segundo = new EventoPrueba("segundo") { OcurridoEn = primero.OcurridoEn.AddSeconds(1) };

        await PublicarAsync(primero, segundo);
        await EsperarAsync(async () =>
            await ConsultarAsync(c => c.Outbox.AnyAsync(m => m.Id == primero.Id && m.Intentos > 0, Cancelacion))
        );
        var pendiente = await ConsultarAsync(c => c.Outbox.SingleAsync(m => m.Id == segundo.Id, Cancelacion));
        pendiente.PublicadoEn.Should().BeNull();
        pendiente.Intentos.Should().Be(0);

        await ConCanalAsync(async canal => await canal.QueueDeleteAsync("llena"));
        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("segundo")));
        _recibidos.Where(t => t is "primero" or "segundo").Distinct().Should().Equal("primero", "segundo");
    }

    [Fact]
    public async Task Un_consumidor_puede_armar_el_evento_desde_la_entrega_con_su_clave_y_su_JSON()
    {
        // El host de la clase sigue con su consumidor: este escucha otra clave, en otra cola.
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddConfiguration(_host.Services.GetRequiredService<IConfiguration>());
        builder.Services.AddJulyOracle<ContextoPrueba>(builder.Configuration, "bloques");
        builder.Services.AddJulyMensajeria<ContextoPrueba>(builder.Configuration);
        builder.Services.AddSingleton(new Testigos(_recibidos, _intentos));
        builder.Services.AddSingleton<ILogger>(new RegistroEnMemoria(_registro));
        builder.Services.AddHostedService<ConsumidorCrudo>();
        using var host = builder.Build();
        await host.StartAsync(Cancelacion);
        await EsperarAsync(() => ConsumidorListoAsync("bloques.cruda.#"));

        await ConCanalAsync(async canal =>
            await canal.BasicPublishAsync("july.eventos", "cruda.una", "[1]"u8.ToArray(), Cancelacion)
        );

        await EsperarAsync(() => Task.FromResult(_recibidos.Contains("cruda.una [1]")));
        await host.StopAsync(Cancelacion);
    }

    internal static async Task ReenviarAsync(TcpListener escucha, Uri destino, CancellationToken cancelacion)
    {
        var conexiones = new List<Task>();
        try
        {
            while (true)
            {
                var entrante = await escucha.AcceptTcpClientAsync(cancelacion);
                conexiones.Add(UnirAsync(entrante, destino, cancelacion));
            }
        }
        catch (OperationCanceledException)
        {
            await Task.WhenAll(conexiones);
        }
    }

    private static async Task UnirAsync(TcpClient entrante, Uri destino, CancellationToken cancelacion)
    {
        using var origen = entrante;
        using var salida = new TcpClient();
        try
        {
            await salida.ConnectAsync(destino.Host, destino.Port, cancelacion);
            await Task.WhenAny(
                origen.GetStream().CopyToAsync(salida.GetStream(), cancelacion),
                salida.GetStream().CopyToAsync(origen.GetStream(), cancelacion)
            );
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException)
        {
            // Cierre de cualquiera de los dos extremos.
        }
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

    private void AgregarConsumidor(IServiceCollection servicios)
    {
        servicios.AddSingleton(new Testigos(_recibidos, _intentos));
        servicios.AddSingleton<ILogger>(new RegistroEnMemoria(_registro));
        servicios.AddHostedService<ConsumidorPrueba>();
    }

    private async Task EsperarFallidoAsync(string id)
    {
        string? fallido = null;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
                fallido = (await canal.BasicGetAsync("fallidos", autoAck: true))?.BasicProperties.MessageId
            );
            return fallido == id;
        });
    }

    private async Task PublicarAsync(params EventoPrueba[] eventos)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IEventPublisher>();
        foreach (var evento in eventos)
        {
            await publicador.PublishAsync(evento, Cancelacion);
        }

        await alcance.ServiceProvider.GetRequiredService<ContextoPrueba>().SaveChangesAsync(Cancelacion);
    }

    private async Task<T> ConsultarAsync<T>(Func<ContextoPrueba, Task<T>> consulta)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<ContextoPrueba>());
    }

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    private Task<bool> ConsumidorListoAsync() => ConsumidorListoAsync("bloques.prueba.evento");

    private async Task<bool> ConsumidorListoAsync(string cola)
    {
        var consumidores = 0u;
        try
        {
            await ConCanalAsync(async canal =>
                consumidores = (await canal.QueueDeclarePassiveAsync(cola)).ConsumerCount
            );
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return false;
        }

        return consumidores > 0;
    }

    public sealed record EventoPrueba(string Texto) : IntegrationEvent
    {
        public override string ClaveEnrutamiento => "prueba.evento";
    }

    public sealed class ContextoPrueba(DbContextOptions<ContextoPrueba> opciones) : JulyDbContext(opciones, "bloques");

    private sealed record Testigos(ConcurrentQueue<string> Recibidos, ConcurrentQueue<string> Intentos);

    private sealed class RegistroEnMemoria(ConcurrentQueue<string> mensajes) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => mensajes.Enqueue(formatter(state, exception));
    }

    private sealed class ConsumidorPrueba(
        IServiceScopeFactory alcances,
        ConexionRabbitMq conexion,
        IOptions<OpcionesRabbitMq> opciones,
        Testigos testigos,
        ILogger registro
    ) : IdempotentConsumer<EventoPrueba, ContextoPrueba>(alcances, conexion, opciones, registro)
    {
        protected override string ClaveEnrutamiento => "prueba.evento";

        protected override Task ProcesarAsync(
            EventoPrueba evento,
            ContextoPrueba contexto,
            IServiceProvider servicios,
            CancellationToken cancelacion
        )
        {
            testigos.Intentos.Enqueue(evento.Texto);
            if (
                evento.Texto.StartsWith("falla", StringComparison.Ordinal)
                || (evento.Texto == "pasajero" && testigos.Intentos.Count(t => t == "pasajero") == 1)
            )
            {
                throw new InvalidOperationException("Fallo de prueba.");
            }

            testigos.Recibidos.Enqueue(evento.Texto);
            return Task.CompletedTask;
        }

        protected override async Task AlAgotarAsync(
            EventoPrueba evento,
            ContextoPrueba contexto,
            IServiceProvider servicios,
            CancellationToken cancelacion
        )
        {
            testigos.Intentos.Enqueue($"agotado: {evento.Texto}");
            if (evento.Texto == "falla hasta el aviso")
            {
                throw new InvalidOperationException("Fallo del aviso.");
            }

            if (evento.Texto is "falla avisando" or "falla y el aviso tropieza")
            {
                await servicios
                    .GetRequiredService<IEventPublisher>()
                    .PublishAsync(new EventoPrueba($"aviso de {evento.Texto}"), cancelacion);
            }

            // Lo publicado en el intento que falla no se guarda.
            if (
                evento.Texto == "falla y el aviso tropieza"
                && testigos.Intentos.Count(t => t == $"agotado: {evento.Texto}") == 1
            )
            {
                throw new InvalidOperationException("Tropiezo del aviso.");
            }
        }
    }

    private sealed class ConsumidorCrudo(
        IServiceScopeFactory alcances,
        ConexionRabbitMq conexion,
        IOptions<OpcionesRabbitMq> opciones,
        Testigos testigos,
        ILogger registro
    ) : IdempotentConsumer<EventoPrueba, ContextoPrueba>(alcances, conexion, opciones, registro)
    {
        protected override string ClaveEnrutamiento => "cruda.#";

        protected override EventoPrueba Leer(BasicDeliverEventArgs entrega) =>
            new($"{entrega.RoutingKey} {Encoding.UTF8.GetString(entrega.Body.Span)}");

        protected override Task ProcesarAsync(
            EventoPrueba evento,
            ContextoPrueba contexto,
            IServiceProvider servicios,
            CancellationToken cancelacion
        )
        {
            testigos.Recibidos.Enqueue(evento.Texto);
            return Task.CompletedTask;
        }
    }
}
