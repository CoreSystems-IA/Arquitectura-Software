using System.Collections.Concurrent;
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
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Tests.Shared.Fixtures;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.BuildingBlocks.IntegrationTests;

/// <summary>Outbox, inbox, publicador y consumidor con Oracle y RabbitMQ reales.</summary>
public sealed class MensajeriaTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static string? _cadena;

    private readonly ConcurrentQueue<string> _recibidos = new();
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
            }
        );
        builder.Services.AddJulyOracle<ContextoPrueba>(builder.Configuration, "bloques");
        builder.Services.AddJulyMensajeria<ContextoPrueba>(builder.Configuration);
        builder.Services.AddSingleton(_recibidos);
        builder.Services.AddHostedService<ConsumidorPrueba>();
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

        string? fallido = null;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
                fallido = (await canal.BasicGetAsync("fallidos", autoAck: true))?.BasicProperties.MessageId
            );
            return fallido is not null;
        });
        fallido.Should().Be(evento.Id.ToString());
        (await ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == evento.Id, Cancelacion))).Should().BeFalse();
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

    private static async Task EsperarAsync(Func<Task<bool>> condicion)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (!await condicion())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "la condición esperada no se cumplió a tiempo");
            await Task.Delay(100, Cancelacion);
        }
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

    private async Task<bool> ConsumidorListoAsync()
    {
        var consumidores = 0u;
        try
        {
            await ConCanalAsync(async canal =>
                consumidores = (await canal.QueueDeclarePassiveAsync("bloques.prueba.evento")).ConsumerCount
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

    private sealed class ConsumidorPrueba(
        IServiceScopeFactory alcances,
        ConexionRabbitMq conexion,
        IOptions<OpcionesRabbitMq> opciones,
        ConcurrentQueue<string> recibidos
    ) : IdempotentConsumer<EventoPrueba, ContextoPrueba>(alcances, conexion, opciones, NullLogger.Instance)
    {
        protected override string ClaveEnrutamiento => "prueba.evento";

        protected override Task ProcesarAsync(
            EventoPrueba evento,
            ContextoPrueba contexto,
            IServiceProvider servicios,
            CancellationToken cancelacion
        )
        {
            if (evento.Texto == "falla")
            {
                throw new InvalidOperationException("Fallo de prueba.");
            }

            recibidos.Enqueue(evento.Texto);
            return Task.CompletedTask;
        }
    }
}
