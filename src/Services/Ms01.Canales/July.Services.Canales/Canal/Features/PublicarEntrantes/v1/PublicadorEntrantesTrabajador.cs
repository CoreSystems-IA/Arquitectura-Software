using July.BuildingBlocks.Core.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.Features.PublicarEntrantes.V1;

/// <summary>Saca la cola de entrada cada <c>IntervaloPublicacion</c>.</summary>
public sealed partial class PublicadorEntrantesTrabajador(
    IServiceScopeFactory alcances,
    IOptions<OpcionesCanales> opciones,
    ILogger<PublicadorEntrantesTrabajador> registro
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var temporizador = new PeriodicTimer(opciones.Value.IntervaloPublicacion);
        do
        {
            // Un fallo de Redis o de Oracle no puede tumbar el host: se reintenta en el próximo ciclo.
            try
            {
                await using var alcance = alcances.CreateAsyncScope();
                await alcance
                    .ServiceProvider.GetRequiredService<ICommandHandler<PublicarEntrantesComando, int>>()
                    .HandleAsync(new(), stoppingToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                Fallo(registro, ex);
            }
        } while (await temporizador.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "No se pudo publicar la cola de entrada; reintenta.")]
    private static partial void Fallo(ILogger registro, Exception ex);
}
