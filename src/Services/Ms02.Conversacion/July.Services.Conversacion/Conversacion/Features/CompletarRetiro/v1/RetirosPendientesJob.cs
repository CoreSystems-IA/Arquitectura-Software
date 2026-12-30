using July.BuildingBlocks.Core.Cqrs;
using Quartz;

namespace July.Services.Conversaciones.Features.CompletarRetiro.V1;

/// <summary>Solo dispara; la lógica es de <see cref="CompletarRetirosManejador"/>.</summary>
[DisallowConcurrentExecution]
public sealed class RetirosPendientesJob(ICommandHandler<CompletarRetirosComando, int> completar) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        await completar.HandleAsync(new(), context.CancellationToken).ConfigureAwait(false);
    }
}
