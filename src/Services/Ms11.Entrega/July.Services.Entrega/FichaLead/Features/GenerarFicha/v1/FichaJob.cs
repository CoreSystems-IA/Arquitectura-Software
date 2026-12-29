using July.BuildingBlocks.Core.Cqrs;
using Quartz;

namespace July.Services.Entrega.Features.GenerarFicha.V1;

/// <summary>Solo dispara; la lógica es de <see cref="GenerarPendientesManejador"/>.</summary>
[DisallowConcurrentExecution]
public sealed class FichaJob(ICommandHandler<GenerarPendientesComando, int> generar) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        await generar.HandleAsync(new(), context.CancellationToken).ConfigureAwait(false);
    }
}
