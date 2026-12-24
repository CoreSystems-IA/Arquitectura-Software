using System.Text;
using July.BuildingBlocks.Persistence.Oracle;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace July.BuildingBlocks.Messaging.RabbitMQ;

/// <summary>
/// Publica en RabbitMQ los eventos del outbox del servicio, en orden de ocurrencia y con confirmación
/// del broker. Si hay varias réplicas, un evento puede salir dos veces: por eso los consumidores son
/// idempotentes (<see cref="IdempotentConsumer{TEvento, TContexto}"/>).
/// </summary>
public sealed class OutboxDispatcher<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<OutboxDispatcher<TContexto>> registro
) : BackgroundService
    where TContexto : JulyDbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var config = opciones.Value;
        IChannel? canal = null;
        using var temporizador = new PeriodicTimer(config.IntervaloOutbox);
        try
        {
            do
            {
                // Un fallo de Oracle o de RabbitMQ no puede tumbar el host ni dejar un canal cerrado para siempre.
                try
                {
                    if (canal is not { IsOpen: true })
                    {
                        if (canal is not null)
                        {
                            await canal.DisposeAsync().ConfigureAwait(false);
                        }

                        canal = await AbrirCanalAsync(config, stoppingToken).ConfigureAwait(false);
                    }

                    await PublicarLoteAsync(canal, config, stoppingToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Registros.FalloDespacho(registro, ex);
                }
            } while (await temporizador.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        finally
        {
            if (canal is not null)
            {
                await canal.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<IChannel> AbrirCanalAsync(OpcionesRabbitMq config, CancellationToken cancelacion)
    {
        var canal = await conexion.AbrirCanalAsync(confirmaciones: true, cancelacion).ConfigureAwait(false);
        await canal
            .ExchangeDeclareAsync(
                config.Exchange,
                ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                cancellationToken: cancelacion
            )
            .ConfigureAwait(false);
        return canal;
    }

    private async Task PublicarLoteAsync(IChannel canal, OpcionesRabbitMq config, CancellationToken cancelacion)
    {
        await using var alcance = alcances.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<TContexto>();

        var pendientes = await contexto
            .Outbox.Where(m => m.PublicadoEn == null && m.Intentos < config.MaximoIntentos)
            .OrderBy(m => m.OcurridoEn)
            .Take(config.TamanoLote)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

        foreach (var mensaje in pendientes)
        {
            try
            {
                var propiedades = new BasicProperties
                {
                    MessageId = mensaje.Id.ToString(),
                    Type = mensaje.Tipo,
                    ContentType = "application/json",
                    DeliveryMode = DeliveryModes.Persistent,
                    Timestamp = new AmqpTimestamp(mensaje.OcurridoEn.ToUnixTimeSeconds()),
                    AppId = config.Servicio,
                    Headers = new Dictionary<string, object?> { ["traceparent"] = mensaje.Traceparent },
                };
                await canal
                    .BasicPublishAsync(
                        config.Exchange,
                        mensaje.ClaveEnrutamiento,
                        mandatory: false,
                        propiedades,
                        Encoding.UTF8.GetBytes(mensaje.Contenido),
                        cancelacion
                    )
                    .ConfigureAwait(false);
                mensaje.PublicadoEn = DateTimeOffset.UtcNow;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                mensaje.Intentos++;
                mensaje.UltimoError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
                Registros.FalloPublicacion(registro, mensaje.Id, mensaje.Intentos, ex);
                break; // Se conserva el orden: el resto del lote espera al siguiente ciclo.
            }
        }

        await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
    }
}
