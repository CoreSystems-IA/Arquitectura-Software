using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace July.BuildingBlocks.Messaging.RabbitMQ;

/// <summary>
/// Consumidor sin base de datos para avisos que solo importan ahora: cada réplica declara su cola exclusiva, que
/// desaparece con ella. Sin confirmación, reintentos ni inbox: lo que falle o llegue con la réplica caída se pierde.
/// </summary>
public abstract class ConsumidorEfimero(
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger registro
) : BackgroundService
{
    /// <summary>Claves de enrutamiento a las que se suscribe la cola.</summary>
    protected abstract IReadOnlyCollection<string> Claves { get; }

    private string Nombre => $"{opciones.Value.Servicio}.efimero";

    protected abstract Task RecibirAsync(string clave, ReadOnlyMemory<byte> cuerpo, CancellationToken cancelacion);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Un corte del broker no tumba el host: se vuelve a suscribir.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumirAsync(stoppingToken).ConfigureAwait(false);
                Registros.SuscripcionPerdida(registro, Nombre, null);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                Registros.SuscripcionPerdida(registro, Nombre, ex);
            }

            await Task.Delay(opciones.Value.EsperaReconexion, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task ConsumirAsync(CancellationToken cancelacion)
    {
        var config = opciones.Value;
        await using var canal = await conexion
            .AbrirCanalAsync(confirmaciones: false, cancelacion)
            .ConfigureAwait(false);
        var cerrado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        canal.ChannelShutdownAsync += (_, _) =>
        {
            cerrado.TrySetResult();
            return Task.CompletedTask;
        };
        await canal
            .ExchangeDeclareAsync(
                config.Exchange,
                ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                cancellationToken: cancelacion
            )
            .ConfigureAwait(false);

        // Nombre del broker: una cola distinta por réplica.
        var cola = (await canal.QueueDeclareAsync(cancellationToken: cancelacion).ConfigureAwait(false)).QueueName;
        foreach (var clave in Claves)
        {
            await canal
                .QueueBindAsync(cola, config.Exchange, clave, cancellationToken: cancelacion)
                .ConfigureAwait(false);
        }

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.ReceivedAsync += async (_, entrega) =>
        {
            try
            {
                await RecibirAsync(entrega.RoutingKey, entrega.Body, cancelacion).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                Registros.FalloConsumo(registro, Nombre, entrega.BasicProperties.MessageId, ex);
            }
        };
        await canal.BasicConsumeAsync(cola, autoAck: true, consumidor, cancelacion).ConfigureAwait(false);
        await cerrado.Task.WaitAsync(cancelacion).ConfigureAwait(false);
    }
}
