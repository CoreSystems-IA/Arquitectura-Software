using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace July.BuildingBlocks.Messaging.RabbitMQ;

/// <summary>
/// Consumidor de un evento de integración. Cada servicio declara su cola (<c>servicio.evento</c>) y la
/// enlaza a la clave del evento. El efecto y la marca en el inbox se guardan en la misma transacción,
/// así que una entrega repetida no se procesa dos veces.
/// </summary>
public abstract class IdempotentConsumer<TEvento, TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger registro
) : BackgroundService
    where TEvento : IntegrationEvent
    where TContexto : JulyDbContext
{
    private const int Intentos = 3;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Clave de enrutamiento a la que se suscribe (la misma que publica el emisor).</summary>
    protected abstract string ClaveEnrutamiento { get; }

    private string Consumidor => $"{opciones.Value.Servicio}.{ClaveEnrutamiento}";

    /// <summary>Aplica el efecto del evento. No llama a <c>SaveChangesAsync</c>: lo hace la clase base.</summary>
    protected abstract Task ProcesarAsync(
        TEvento evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    );

    /// <summary>
    /// Se llama al agotar los intentos, en un alcance nuevo y antes de mandar el mensaje a fallidos; la clase base
    /// guarda lo que deje en el contexto y, si algo falla, lo reintenta como al procesar. No marca el inbox del evento: se puede volver a procesar.
    /// </summary>
    protected virtual Task AlAgotarAsync(
        TEvento evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    ) => Task.CompletedTask;

    /// <summary>
    /// Arma el evento desde la entrega; lo que lance manda el mensaje a fallidos sin reintentar. Se sustituye
    /// cuando hace falta la clave o el JSON sin tipo.
    /// </summary>
    protected virtual TEvento Leer(BasicDeliverEventArgs entrega)
    {
        ArgumentNullException.ThrowIfNull(entrega);
        return JsonSerializer.Deserialize<TEvento>(entrega.Body.Span, Json)
            ?? throw new InvalidOperationException("El evento llegó vacío.");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Ni RabbitMQ caído al arrancar ni un canal cerrado pueden tumbar el host.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumirAsync(stoppingToken).ConfigureAwait(false);
                Registros.SuscripcionPerdida(registro, Consumidor, null);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                Registros.SuscripcionPerdida(registro, Consumidor, ex);
            }

            await Task.Delay(opciones.Value.EsperaReconexion, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Se suscribe y vuelve cuando el canal se cierra.</summary>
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
        await canal
            .QueueDeclareAsync(
                Consumidor,
                durable: true,
                exclusive: false,
                autoDelete: false,
                cancellationToken: cancelacion
            )
            .ConfigureAwait(false);
        await canal
            .QueueBindAsync(Consumidor, config.Exchange, ClaveEnrutamiento, cancellationToken: cancelacion)
            .ConfigureAwait(false);
        await canal.BasicQosAsync(0, 10, global: false, cancelacion).ConfigureAwait(false);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.ReceivedAsync += (_, entrega) => RecibirAsync(canal, entrega, cancelacion);
        await canal.BasicConsumeAsync(Consumidor, autoAck: false, consumidor, cancelacion).ConfigureAwait(false);
        await cerrado.Task.WaitAsync(cancelacion).ConfigureAwait(false);
    }

    private async Task RecibirAsync(IChannel canal, BasicDeliverEventArgs entrega, CancellationToken cancelacion)
    {
        if (await AplicarAsync(entrega, cancelacion).ConfigureAwait(false))
        {
            await canal.BasicAckAsync(entrega.DeliveryTag, multiple: false, cancelacion).ConfigureAwait(false);
        }
        else
        {
            // Sin reencolar: la cola de mensajes fallidos se configura con la política de RabbitMQ (deployments/configs/rabbitmq).
            await canal
                .BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: false, cancelacion)
                .ConfigureAwait(false);
        }
    }

    private async Task<bool> AplicarAsync(BasicDeliverEventArgs entrega, CancellationToken cancelacion)
    {
        var id = entrega.BasicProperties.MessageId;
        TEvento evento;
        try
        {
            evento = Leer(entrega);
        }
        catch (Exception ex)
        {
            // Reintentar no arregla un mensaje ilegible.
            Registros.FalloConsumo(registro, Consumidor, id, ex);
            return false;
        }

        var aplicado = await ReintentarAsync(
                async (contexto, servicios) =>
                {
                    if (!await contexto.YaProcesadoAsync(evento.Id, Consumidor, cancelacion).ConfigureAwait(false))
                    {
                        await ProcesarAsync(evento, contexto, servicios, cancelacion).ConfigureAwait(false);
                        contexto.MarcarProcesado(evento.Id, Consumidor);
                        await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
                    }
                },
                id,
                cancelacion
            )
            .ConfigureAwait(false);
        if (!aplicado)
        {
            await ReintentarAsync(
                    async (contexto, servicios) =>
                    {
                        await AlAgotarAsync(evento, contexto, servicios, cancelacion).ConfigureAwait(false);
                        await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
                    },
                    id,
                    cancelacion
                )
                .ConfigureAwait(false);
        }

        return aplicado;
    }

    /// <summary><c>false</c> si falló todos los intentos; el último fallo queda registrado.</summary>
    private async Task<bool> ReintentarAsync(
        Func<TContexto, IServiceProvider, Task> accion,
        string? id,
        CancellationToken cancelacion
    )
    {
        for (var intento = 1; ; intento++)
        {
            try
            {
                // Alcance nuevo: el DbContext del intento fallido no se reutiliza.
                await using var alcance = alcances.CreateAsyncScope();
                var contexto = alcance.ServiceProvider.GetRequiredService<TContexto>();
                await accion(contexto, alcance.ServiceProvider).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                if (intento == Intentos)
                {
                    Registros.FalloConsumo(registro, Consumidor, id, ex);
                    return false;
                }

                Registros.ReintentoConsumo(registro, Consumidor, intento, id, ex);
                await Task.Delay(opciones.Value.EsperaReintento * intento, cancelacion).ConfigureAwait(false);
            }
        }
    }
}
