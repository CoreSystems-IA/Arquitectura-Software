using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Features.ReactivarLead.V1;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;

namespace July.Services.Asignacion.Features.ProcesarAsignacion.V1;

/// <summary>Devuelve cuántos leads cambiaron.</summary>
public sealed record ProcesarPendientesComando : ICommand<int>;

/// <summary>Cada lead va en su propio alcance: el fallo de uno no toca a los demás.</summary>
public sealed partial class ProcesarPendientesManejador(
    IServiceScopeFactory alcances,
    TimeProvider reloj,
    ILogger<ProcesarPendientesManejador> registro
) : ICommandHandler<ProcesarPendientesComando, int>
{
    public const int Lote = 100;

    public async Task<Result<int>> HandleAsync(ProcesarPendientesComando comando, CancellationToken cancelacion)
    {
        var asignadas = await PorCadaAsync<ProcesarAsignacionComando>(
                (a, ahora) => a.PendientesAsync(ahora, Lote, cancelacion),
                id => new(id),
                cancelacion
            )
            .ConfigureAwait(false);
        var reactivadas = await PorCadaAsync<ReactivarLeadComando>(
                (a, ahora) => a.PorReactivarAsync(ahora, Lote, cancelacion),
                id => new(id),
                cancelacion
            )
            .ConfigureAwait(false);
        return asignadas + reactivadas;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falló un pendiente del lead {IdLead} ({Tipo}).")]
    private static partial void Fallo(ILogger registro, Guid idLead, string tipo);

    private async Task<int> PorCadaAsync<TComando>(
        Func<IAsignacionRepositorio, DateTimeOffset, Task<IReadOnlyList<Guid>>> pendientes,
        Func<Guid, TComando> comando,
        CancellationToken cancelacion
    )
        where TComando : ICommand<bool>
    {
        IReadOnlyList<Guid> lote;
        await using (var alcance = alcances.CreateAsyncScope())
        {
            lote = await pendientes(
                    alcance.ServiceProvider.GetRequiredService<IAsignacionRepositorio>(),
                    reloj.GetUtcNow()
                )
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

/// <summary>Solo dispara; la lógica es de <see cref="ProcesarPendientesManejador"/>.</summary>
[DisallowConcurrentExecution]
public sealed class AsignacionJob(ICommandHandler<ProcesarPendientesComando, int> procesar) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        await procesar.HandleAsync(new(), context.CancellationToken).ConfigureAwait(false);
    }
}
