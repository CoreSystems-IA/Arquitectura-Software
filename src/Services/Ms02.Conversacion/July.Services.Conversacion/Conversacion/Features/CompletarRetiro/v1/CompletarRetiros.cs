using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace July.Services.Conversaciones.Features.CompletarRetiro.V1;

/// <summary>Devuelve cuántos quedaron completados.</summary>
public sealed record CompletarRetirosComando : ICommand<int>;

/// <summary>
/// Reintenta los retiros que MS-04 no registró, cada uno en su propio alcance. Ninguno se descarta por antigüedad
/// ni por número de intentos.
/// </summary>
public sealed partial class CompletarRetirosManejador(
    IServiceScopeFactory alcances,
    ILogger<CompletarRetirosManejador> registro
) : ICommandHandler<CompletarRetirosComando, int>
{
    public const int Lote = 100;

    public async Task<Result<int>> HandleAsync(CompletarRetirosComando comando, CancellationToken cancelacion)
    {
        var completados = 0;
        var omitidos = 0;
        IReadOnlyList<RetiroPendiente> lote;
        do
        {
            await using (var alcance = alcances.CreateAsyncScope())
            {
                lote = await alcance
                    .ServiceProvider.GetRequiredService<IConversacionRepositorio>()
                    .RetirosAsync(omitidos, Lote, cancelacion)
                    .ConfigureAwait(false);
            }

            foreach (var pendiente in lote)
            {
                try
                {
                    await using var alcance = alcances.CreateAsyncScope();
                    var resultado = await alcance
                        .ServiceProvider.GetRequiredService<ICommandHandler<CompletarRetiroComando, bool>>()
                        .HandleAsync(new(pendiente.Clave), cancelacion)
                        .ConfigureAwait(false);
                    if (resultado.Valor)
                    {
                        completados++;
                    }
                    else
                    {
                        omitidos++;
                    }
                }
                catch (Exception ex) when (!cancelacion.IsCancellationRequested)
                {
                    // Ni la clave ni el mensaje de la excepción: pueden identificar a la persona.
                    Fallo(registro, pendiente.RecibidoEn, ex.GetType().Name);
                    omitidos++;
                }
            }
        } while (lote.Count == Lote);

        return completados;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sigue pendiente el retiro recibido el {RecibidoEn} ({Tipo}).")]
    private static partial void Fallo(ILogger registro, DateTimeOffset recibidoEn, string tipo);
}
