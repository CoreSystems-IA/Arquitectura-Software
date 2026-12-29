using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Notificaciones.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;

namespace July.Services.Notificaciones.Features.EntregarAviso.V1;

/// <summary>Devuelve cuántos avisos salieron.</summary>
public sealed record EntregarPendientesComando : ICommand<int>;

/// <summary>Cada aviso va en su propio alcance: el fallo de uno no toca a los demás.</summary>
public sealed partial class EntregarPendientesManejador(
    IServiceScopeFactory alcances,
    TimeProvider reloj,
    ILogger<EntregarPendientesManejador> registro
) : ICommandHandler<EntregarPendientesComando, int>
{
    public const int Lote = 100;

    public async Task<Result<int>> HandleAsync(EntregarPendientesComando comando, CancellationToken cancelacion)
    {
        IReadOnlyList<Guid> lote;
        await using (var alcance = alcances.CreateAsyncScope())
        {
            lote = await alcance
                .ServiceProvider.GetRequiredService<IAvisoRepositorio>()
                .PendientesAsync(reloj.GetUtcNow(), Lote, cancelacion)
                .ConfigureAwait(false);
        }

        var enviados = 0;
        foreach (var id in lote)
        {
            try
            {
                await using var alcance = alcances.CreateAsyncScope();
                var resultado = await alcance
                    .ServiceProvider.GetRequiredService<ICommandHandler<EntregarAvisoComando, bool>>()
                    .HandleAsync(new(id), cancelacion)
                    .ConfigureAwait(false);
                enviados += resultado.Valor ? 1 : 0;
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                Fallo(registro, id, ex.GetType().Name);
            }
        }

        return enviados;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falló el aviso pendiente {IdAviso} ({Tipo}).")]
    private static partial void Fallo(ILogger registro, Guid idAviso, string tipo);
}

/// <summary>Solo dispara; la lógica es de <see cref="EntregarPendientesManejador"/>.</summary>
[DisallowConcurrentExecution]
public sealed class EntregaJob(ICommandHandler<EntregarPendientesComando, int> entregar) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        await entregar.HandleAsync(new(), context.CancellationToken).ConfigureAwait(false);
    }
}
