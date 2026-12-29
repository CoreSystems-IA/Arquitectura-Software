using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace July.Services.Entrega.Features.GenerarFicha.V1;

/// <summary>Devuelve cuántas fichas quedaron armadas.</summary>
public sealed record GenerarPendientesComando : ICommand<int>;

/// <summary>Cada ficha va en su propio alcance: el fallo de una no toca a las demás.</summary>
public sealed partial class GenerarPendientesManejador(
    IServiceScopeFactory alcances,
    TimeProvider reloj,
    ILogger<GenerarPendientesManejador> registro
) : ICommandHandler<GenerarPendientesComando, int>
{
    public const int Lote = 100;

    public async Task<Result<int>> HandleAsync(GenerarPendientesComando comando, CancellationToken cancelacion)
    {
        IReadOnlyList<Guid> lote;
        await using (var alcance = alcances.CreateAsyncScope())
        {
            lote = await alcance
                .ServiceProvider.GetRequiredService<IFichaRepositorio>()
                .PendientesAsync(reloj.GetUtcNow(), Lote, cancelacion)
                .ConfigureAwait(false);
        }

        var armadas = 0;
        foreach (var id in lote)
        {
            try
            {
                await using var alcance = alcances.CreateAsyncScope();
                var resultado = await alcance
                    .ServiceProvider.GetRequiredService<ICommandHandler<GenerarFichaComando, bool>>()
                    .HandleAsync(new(id), cancelacion)
                    .ConfigureAwait(false);
                armadas += resultado.Valor ? 1 : 0;
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                // Solo el tipo: el mensaje de la excepción puede traer datos.
                Fallo(registro, id, ex.GetType().Name);
            }
        }

        return armadas;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo armar la ficha del lead {IdLead} ({Tipo}).")]
    private static partial void Fallo(ILogger registro, Guid idLead, string tipo);
}
