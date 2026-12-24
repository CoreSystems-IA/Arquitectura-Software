using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace July.Services.Conversaciones.Features.VencerPlazo.V1;

/// <summary><c>Conversacion:TiempoAbandono</c>.</summary>
public sealed record OpcionesAbandono(TimeSpan TiempoAbandono);

/// <summary>Devuelve cuántas quedaron abandonadas.</summary>
public sealed record VencerPlazoComando : ICommand<int>;

/// <summary>
/// <c>July.vencerPlazo(RESPUESTA_PROSPECTO)</c> (CU-08 flujo 2, paso 24e): cada conversación vencida va en su propio
/// alcance (su transacción y su contexto), así el fallo de una no toca a las demás.
/// </summary>
public sealed partial class VencerPlazoManejador(
    IServiceScopeFactory alcances,
    TimeProvider reloj,
    OpcionesAbandono opciones,
    ILogger<VencerPlazoManejador> registro
) : ICommandHandler<VencerPlazoComando, int>
{
    public const int Lote = 100;

    public async Task<Result<int>> HandleAsync(VencerPlazoComando comando, CancellationToken cancelacion)
    {
        var limite = reloj.GetUtcNow() - opciones.TiempoAbandono;
        var abandonadas = 0;
        var omitidas = 0;
        IReadOnlyList<Guid> lote;
        do
        {
            await using (var alcance = alcances.CreateAsyncScope())
            {
                // Las abandonadas salen de la consulta; las que no, se saltan para no atascar el lote.
                lote = await alcance
                    .ServiceProvider.GetRequiredService<IConversacionRepositorio>()
                    .VencidasAsync(limite, omitidas, Lote, cancelacion)
                    .ConfigureAwait(false);
            }

            foreach (var id in lote)
            {
                try
                {
                    await using var alcance = alcances.CreateAsyncScope();
                    var resultado = await alcance
                        .ServiceProvider.GetRequiredService<ICommandHandler<AbandonarConversacionComando, bool>>()
                        .HandleAsync(new(id, limite), cancelacion)
                        .ConfigureAwait(false);
                    if (resultado.Valor)
                    {
                        abandonadas++;
                    }
                    else
                    {
                        omitidas++;
                    }
                }
                catch (Exception ex) when (!cancelacion.IsCancellationRequested)
                {
                    // Solo el tipo: el mensaje de la excepción puede traer datos.
                    Fallo(registro, id, ex.GetType().Name);
                    omitidas++;
                }
            }
        } while (lote.Count == Lote);

        return abandonadas;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No se pudo marcar abandonada la conversación {IdConversacion} ({Tipo})."
    )]
    private static partial void Fallo(ILogger registro, Guid idConversacion, string tipo);
}
