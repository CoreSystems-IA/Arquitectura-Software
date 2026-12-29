using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Asignacion.Features.ReactivarLead.V1;

/// <summary>Devuelve <c>true</c> si pidió una reactivación o avisó que se agotaron.</summary>
public sealed record ReactivarLeadComando(Guid IdLead) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 3, pasos 33e y 34e y A6. El intento y el evento se guardan juntos: si otro escribe antes se relee,
/// así que cada recordatorio sin respuesta cuenta una vez.
/// </summary>
public sealed class ReactivarLeadManejador(
    IAsignacionRepositorio asignaciones,
    ICriteriosPrioridad criterios,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ReactivarLeadComando, bool>
{
    public const int Intentos = 3;

    public async Task<Result<bool>> HandleAsync(ReactivarLeadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var vuelta = 0; vuelta < Intentos; vuelta++)
        {
            asignaciones.Olvidar();
            var a = await asignaciones.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
            var ahora = reloj.GetUtcNow();
            if (a is null || !(a.ReactivarEn <= ahora))
            {
                return false;
            }

            var maximo = await criterios.MaxReactivacionesAsync(cancelacion).ConfigureAwait(false);
            if (maximo is not { } tope || a.IdConversacion is null)
            {
                a.PosponerReactivacion(ahora);
                await asignaciones.GuardarAsync(cancelacion).ConfigureAwait(false);
                return false;
            }

            if (a.Reactivar(tope) is { } numero)
            {
                await publicador
                    .PublishAsync(
                        new ReactivacionSolicitada(
                            a.IdLead,
                            a.IdConversacion.Value,
                            a.IdCita!.Value,
                            numero,
                            a.FechaCita!.Value,
                            a.AgenciaCita!
                        )
                        {
                            OcurridoEn = ahora,
                        },
                        cancelacion
                    )
                    .ConfigureAwait(false);
            }
            else
            {
                await publicador
                    .PublishAsync(new ReactivacionesAgotadas(a.IdLead, a.IdAsesor) { OcurridoEn = ahora }, cancelacion)
                    .ConfigureAwait(false);
                await publicador
                    .PublishAsync(
                        new EnviarAviso
                        {
                            IdColaboradorDestino = a.IdAsesor,
                            RolDestino = a.IdAsesor is null ? RolColaborador.JefeComercial : null,
                            Contenido =
                                $"El lead {a.IdLead} no respondió tras {a.Intentos} {(a.Intentos == 1 ? "reactivación" : "reactivaciones")}.",
                        },
                        cancelacion
                    )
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
