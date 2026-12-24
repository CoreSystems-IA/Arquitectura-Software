using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle.Outbox;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace July.BuildingBlocks.Messaging.RabbitMQ;

/// <summary>
/// Publica en el momento y espera la confirmación del broker. Sin outbox no hay reintento: si falla,
/// quien publica decide. Solo para eventos informativos de servicios sin estado.
/// </summary>
public sealed class PublicadorDirecto(ConexionRabbitMq conexion, IOptions<OpcionesRabbitMq> opciones)
    : IEventPublisher,
        IAsyncDisposable
{
    // shortcut: un solo canal y publicaciones en fila; un grupo de canales si el volumen lo pide.
    private readonly SemaphoreSlim _candado = new(1, 1);
    private IChannel? _canal;

    public async Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        var mensaje = OutboxMessage.De(evento);
        var config = opciones.Value;
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
        limite.CancelAfter(config.LimitePublicacion);

        await _candado.WaitAsync(limite.Token).ConfigureAwait(false);
        try
        {
            if (_canal is not { IsOpen: true })
            {
                if (_canal is not null)
                {
                    await _canal.DisposeAsync().ConfigureAwait(false);
                    _canal = null;
                }

                _canal = await conexion.AbrirPublicadorAsync(config, limite.Token).ConfigureAwait(false);
            }

            await _canal.PublicarAsync(config, mensaje, limite.Token).ConfigureAwait(false);
        }
        finally
        {
            _candado.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_canal is not null)
        {
            await _canal.DisposeAsync().ConfigureAwait(false);
        }

        _candado.Dispose();
    }
}
