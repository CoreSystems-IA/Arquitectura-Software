using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Messaging.RabbitMQ;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Tests.Shared.Fixtures;

namespace July.BuildingBlocks.IntegrationTests;

/// <summary>Broker propio: aquí se borran exchanges y las otras pruebas cierran conexiones.</summary>
public sealed class BrokerPropio : IAsyncLifetime
{
    public RabbitMqFixture Rabbit { get; } = new();

    public ValueTask InitializeAsync() => Rabbit.InitializeAsync();

    public ValueTask DisposeAsync() => Rabbit.DisposeAsync();
}

public sealed class PublicadorDirectoTests(BrokerPropio broker) : IClassFixture<BrokerPropio>
{
    private const string Exchange = "july.eventos";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Publica_con_el_formato_del_outbox()
    {
        await using var servicios = Servicios(broker.Rabbit.CadenaConexion);
        var publicador = servicios.GetRequiredService<IEventPublisher>();
        await using var conexion = await ConectarAsync();
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        var cola = await ColaAsync(canal, "directo.formato");
        var evento = new EventoDirecto("uno", "directo.formato") { Traceparent = "00-abc-def-01" };

        await publicador.PublishAsync(evento, Cancelacion);

        var mensaje = (await canal.BasicGetAsync(cola, autoAck: true, Cancelacion))!;
        var propiedades = mensaje.BasicProperties;
        propiedades.MessageId.Should().Be(evento.Id.ToString());
        propiedades.Type.Should().Be(typeof(EventoDirecto).FullName);
        propiedades.AppId.Should().Be("directo");
        propiedades.ContentType.Should().Be("application/json");
        propiedades.DeliveryMode.Should().Be(DeliveryModes.Persistent);
        Encoding.UTF8.GetString((byte[])propiedades.Headers!["traceparent"]!).Should().Be("00-abc-def-01");
        Encoding.UTF8.GetString(mensaje.Body.Span).Should().Contain("\"texto\":\"uno\"");
    }

    [Fact]
    public async Task Las_publicaciones_simultaneas_llegan_todas()
    {
        await using var servicios = Servicios(broker.Rabbit.CadenaConexion);
        var publicador = servicios.GetRequiredService<IEventPublisher>();
        await using var conexion = await ConectarAsync();
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        var cola = await ColaAsync(canal, "directo.varias");

        await Task.WhenAll(
            Enumerable
                .Range(0, 50)
                .Select(i => publicador.PublishAsync(new EventoDirecto($"{i}", "directo.varias"), Cancelacion))
        );

        (await canal.MessageCountAsync(cola, Cancelacion)).Should().Be(50);
    }

    [Fact]
    public async Task Si_el_broker_cierra_el_canal_falla_esa_publicacion_y_la_siguiente_lo_reabre()
    {
        await using var servicios = Servicios(broker.Rabbit.CadenaConexion, "directo.borrado");
        var publicador = servicios.GetRequiredService<IEventPublisher>();
        await publicador.PublishAsync(new EventoDirecto("antes", "x"), Cancelacion);
        await using var conexion = await ConectarAsync();
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await canal.ExchangeDeleteAsync("directo.borrado", cancellationToken: Cancelacion);

        var publicar = () => publicador.PublishAsync(new EventoDirecto("sin exchange", "x"), Cancelacion);
        await publicar.Should().ThrowAsync<Exception>();
        await publicador.PublishAsync(new EventoDirecto("después", "x"), Cancelacion);

        await broker.Rabbit.ControlarAsync("close_all_connections", "prueba");
        await Task.Delay(TimeSpan.FromSeconds(1), Cancelacion);
        await publicador.PublishAsync(new EventoDirecto("tras el corte", "x"), Cancelacion);
    }

    [Fact]
    public async Task Sin_confirmacion_del_broker_la_publicacion_falla()
    {
        await using var servicios = Servicios(broker.Rabbit.CadenaConexion);
        var publicador = servicios.GetRequiredService<IEventPublisher>();
        await using var conexion = await ConectarAsync();
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await canal.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: Cancelacion);
        await canal.QueueDeclareAsync(
            "directo.llena",
            durable: true,
            exclusive: false,
            autoDelete: false,
            new Dictionary<string, object?> { ["x-max-length"] = 0, ["x-overflow"] = "reject-publish" },
            cancellationToken: Cancelacion
        );
        await canal.QueueBindAsync("directo.llena", Exchange, "directo.llena", cancellationToken: Cancelacion);

        var publicar = () => publicador.PublishAsync(new EventoDirecto("no cabe", "directo.llena"), Cancelacion);

        await publicar.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task Un_broker_que_no_responde_no_pasa_del_limite_y_la_cancelacion_se_respeta()
    {
        // Acepta la conexión TCP y nunca contesta.
        using var mudo = new TcpListener(IPAddress.Loopback, 0);
        mudo.Start();
        var puerto = ((IPEndPoint)mudo.LocalEndpoint).Port;
        await using var servicios = Servicios($"amqp://guest:guest@127.0.0.1:{puerto}", limite: "00:00:00.300");
        var publicador = servicios.GetRequiredService<IEventPublisher>();
        var reloj = Stopwatch.StartNew();

        var publicar = () => publicador.PublishAsync(new EventoDirecto("x", "x"), Cancelacion);
        await publicar.Should().ThrowAsync<Exception>();
        reloj.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));

        var cancelado = () =>
            publicador.PublishAsync(new EventoDirecto("x", "x"), new CancellationToken(canceled: true));
        await cancelado.Should().ThrowAsync<OperationCanceledException>();
    }

    private static ServiceProvider Servicios(string cadena, string exchange = Exchange, string limite = "00:00:10")
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:rabbitmq"] = cadena,
                    ["RabbitMq:Servicio"] = "directo",
                    ["RabbitMq:Exchange"] = exchange,
                    ["RabbitMq:LimitePublicacion"] = limite,
                }
            )
            .Build();
        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuracion)
            .AddJulyMensajeriaSinEstado(configuracion)
            .BuildServiceProvider();
    }

    private static async Task<string> ColaAsync(IChannel canal, string clave)
    {
        await canal.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: Cancelacion);
        var cola = (await canal.QueueDeclareAsync(clave, durable: true, exclusive: false, autoDelete: false)).QueueName;
        await canal.QueueBindAsync(cola, Exchange, clave, cancellationToken: Cancelacion);
        return cola;
    }

    private Task<IConnection> ConectarAsync() =>
        new ConnectionFactory { Uri = new Uri(broker.Rabbit.CadenaConexion) }.CreateConnectionAsync(Cancelacion);

    private sealed record EventoDirecto(string Texto, string Destino) : IntegrationEvent
    {
        public override string ClaveEnrutamiento => Destino;
    }
}
