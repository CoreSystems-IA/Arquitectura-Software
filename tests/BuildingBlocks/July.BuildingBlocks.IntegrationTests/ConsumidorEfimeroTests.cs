using System.Collections.Concurrent;
using System.Text;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Messaging.RabbitMQ;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace July.BuildingBlocks.IntegrationTests;

public sealed class ConsumidorEfimeroTests(BrokerPropio broker) : IClassFixture<BrokerPropio>
{
    private const string Clave = "efimero.prueba";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cada_replica_recibe_su_copia_y_un_fallo_o_un_corte_no_la_dejan_sorda()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:rabbitmq"] = broker.Rabbit.CadenaConexion,
                    ["RabbitMq:Servicio"] = "efimero",
                    ["RabbitMq:EsperaReconexion"] = "00:00:00.100",
                }
            )
            .Build();
        await using var servicios = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuracion)
            .AddJulyMensajeriaSinEstado(configuracion)
            .BuildServiceProvider();
        var publicador = servicios.GetRequiredService<IEventPublisher>();
        using Replica una = Nueva(servicios);
        using Replica otra = Nueva(servicios);
        await una.StartAsync(Cancelacion);
        await otra.StartAsync(Cancelacion);

        await PublicarHastaQueLlegueAsync(publicador, "falla", una, otra);
        await PublicarHastaQueLlegueAsync(publicador, "despues-del-fallo", una, otra);
        await broker.Rabbit.ControlarAsync("close_all_connections", "prueba");
        await PublicarHastaQueLlegueAsync(publicador, "despues-del-corte", una, otra);

        await una.StopAsync(Cancelacion);
        await otra.StopAsync(Cancelacion);
    }

    private static Replica Nueva(IServiceProvider servicios) =>
        new(
            servicios.GetRequiredService<ConexionRabbitMq>(),
            servicios.GetRequiredService<IOptions<OpcionesRabbitMq>>()
        );

    private static async Task PublicarHastaQueLlegueAsync(
        IEventPublisher publicador,
        string texto,
        params Replica[] replicas
    )
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
        limite.CancelAfter(TimeSpan.FromSeconds(30));
        while (!replicas.All(r => r.Recibidos.Any(c => c.Contains(texto, StringComparison.Ordinal))))
        {
            try
            {
                await publicador.PublishAsync(new Prueba(texto), limite.Token);
            }
            catch (Exception) when (!limite.IsCancellationRequested)
            {
                // El publicador también acaba de perder la conexión.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), limite.Token);
        }
    }

    private sealed record Prueba(string Texto) : IntegrationEvent
    {
        public override string ClaveEnrutamiento => Clave;
    }

    private sealed class Replica(ConexionRabbitMq conexion, IOptions<OpcionesRabbitMq> opciones)
        : ConsumidorEfimero(conexion, opciones, NullLogger.Instance)
    {
        public ConcurrentQueue<string> Recibidos { get; } = new();

        protected override IReadOnlyCollection<string> Claves => [Clave];

        protected override Task RecibirAsync(string clave, ReadOnlyMemory<byte> cuerpo, CancellationToken cancelacion)
        {
            var texto = Encoding.UTF8.GetString(cuerpo.Span);
            Recibidos.Enqueue(texto);
            return texto.Contains("\"falla\"", StringComparison.Ordinal)
                ? throw new InvalidOperationException("fallo de prueba")
                : Task.CompletedTask;
        }
    }
}
