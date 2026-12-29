using July.BuildingBlocks.Core.Cqrs;
using July.Services.Agenda.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;

namespace July.Services.Agenda.Features.VencerRecordatorio.V1;

/// <summary>Solo dispara. Cada cita va en su propio alcance: el fallo de una no toca a las demás.</summary>
[DisallowConcurrentExecution]
public sealed partial class RecordatorioJob(
    IServiceScopeFactory alcances,
    TimeProvider reloj,
    ILogger<RecordatorioJob> registro
) : IJob
{
    public const int Lote = 100;

    public async Task Execute(IJobExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var cancelacion = context.CancellationToken;
        IReadOnlyList<Guid> lote;
        await using (var alcance = alcances.CreateAsyncScope())
        {
            lote = await alcance
                .ServiceProvider.GetRequiredService<ICitaRepositorio>()
                .ConAvisoAsync(reloj.GetUtcNow(), Lote, cancelacion)
                .ConfigureAwait(false);
        }

        foreach (var id in lote)
        {
            try
            {
                await using var alcance = alcances.CreateAsyncScope();
                await alcance
                    .ServiceProvider.GetRequiredService<ICommandHandler<VencerRecordatorioComando, bool>>()
                    .HandleAsync(new(id), cancelacion)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                // Solo el tipo: el mensaje de la excepción puede traer datos.
                Fallo(registro, id, ex.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falló el recordatorio de la cita {IdCita} ({Tipo}).")]
    private static partial void Fallo(ILogger registro, Guid idCita, string tipo);
}
