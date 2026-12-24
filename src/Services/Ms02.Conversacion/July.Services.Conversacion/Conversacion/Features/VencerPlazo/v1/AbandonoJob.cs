using July.BuildingBlocks.Core.Cqrs;
using Quartz;

namespace July.Services.Conversaciones.Features.VencerPlazo.V1;

/// <summary>Solo dispara; la lógica es de <see cref="VencerPlazoManejador"/>.</summary>
[DisallowConcurrentExecution]
public sealed class AbandonoJob(ICommandHandler<VencerPlazoComando, int> vencer) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        await vencer.HandleAsync(new(), context.CancellationToken).ConfigureAwait(false);
    }
}
