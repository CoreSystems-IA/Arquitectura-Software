using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Shared.Asignacion;

namespace July.Services.Asignacion.Features.ProcesarAsignacion.V1;

/// <summary>Devuelve <c>true</c> si dejó algo guardado.</summary>
public sealed record ProcesarAsignacionComando(Guid IdLead) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 3, pasos 13 a 17 y 18d a 22d. Si otra asignación, la aceptación u otra réplica escriben antes,
/// se descarta todo y se relee; agotados los intentos, queda para la siguiente vuelta.
/// </summary>
public sealed class ProcesarAsignacionManejador(
    IAsignacionRepositorio asignaciones,
    IReglaRepositorio reglas,
    Asignador asignador,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ProcesarAsignacionComando, bool>
{
    public const int Intentos = 5;

    public async Task<Result<bool>> HandleAsync(ProcesarAsignacionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Intentos; intento++)
        {
            asignaciones.Olvidar();
            var asignacion = await asignaciones.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
            var ahora = reloj.GetUtcNow();
            if (asignacion is null || !(asignacion.Pendiente(ahora) || asignacion.Vencida(ahora)))
            {
                return false;
            }

            if (asignacion.Vencida(ahora))
            {
                await publicador
                    .PublishAsync(
                        new PlazoAtencionVencido(
                            asignacion.IdLead,
                            asignacion.IdAsesor!.Value,
                            asignacion.VenceEn!.Value
                        )
                        {
                            OcurridoEn = ahora,
                        },
                        cancelacion
                    )
                    .ConfigureAwait(false);
            }

            var regla = await reglas.VigenteAsync(cancelacion).ConfigureAwait(false);
            if (
                (
                    regla is null
                    || !await asignador.AsignarAsync(asignacion, regla, ahora, cancelacion).ConfigureAwait(false)
                ) && asignacion.QuedarSinAsesor(ahora)
            )
            {
                var motivo = regla is null ? "no hay reglas de enrutamiento publicadas" : "no hay asesor disponible";
                await asignador
                    .AvisarJefeAsync($"El lead {asignacion.IdLead} quedó sin asignar: {motivo}.", cancelacion)
                    .ConfigureAwait(false);
            }

            if (await asignaciones.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }
}
