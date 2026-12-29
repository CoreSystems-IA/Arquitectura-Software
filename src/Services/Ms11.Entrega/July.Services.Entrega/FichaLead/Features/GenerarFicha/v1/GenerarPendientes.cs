using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Features.SincronizarCrm.V1;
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
        var armadas = await PorCadaAsync<IFichaRepositorio, GenerarFichaComando>(
                (fichas, ahora) => fichas.PendientesAsync(ahora, Lote, cancelacion),
                id => new(id),
                cancelacion
            )
            .ConfigureAwait(false);
        // Después de las fichas: lo recién armado sale al CRM en la misma vuelta.
        await PorCadaAsync<ISincronizacionRepositorio, SincronizarCrmComando>(
                (entregas, ahora) => entregas.PendientesAsync(ahora, Lote, cancelacion),
                id => new(id),
                cancelacion
            )
            .ConfigureAwait(false);
        return armadas;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falló un pendiente del lead {IdLead} ({Tipo}).")]
    private static partial void Fallo(ILogger registro, Guid idLead, string tipo);

    private async Task<int> PorCadaAsync<TRepositorio, TComando>(
        Func<TRepositorio, DateTimeOffset, Task<IReadOnlyList<Guid>>> pendientes,
        Func<Guid, TComando> comando,
        CancellationToken cancelacion
    )
        where TRepositorio : notnull
        where TComando : ICommand<bool>
    {
        IReadOnlyList<Guid> lote;
        await using (var alcance = alcances.CreateAsyncScope())
        {
            lote = await pendientes(alcance.ServiceProvider.GetRequiredService<TRepositorio>(), reloj.GetUtcNow())
                .ConfigureAwait(false);
        }

        var hechas = 0;
        foreach (var id in lote)
        {
            try
            {
                await using var alcance = alcances.CreateAsyncScope();
                var resultado = await alcance
                    .ServiceProvider.GetRequiredService<ICommandHandler<TComando, bool>>()
                    .HandleAsync(comando(id), cancelacion)
                    .ConfigureAwait(false);
                hechas += resultado.Valor ? 1 : 0;
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                // Solo el tipo: el mensaje de la excepción puede traer datos.
                Fallo(registro, id, ex.GetType().Name);
            }
        }

        return hechas;
    }
}
