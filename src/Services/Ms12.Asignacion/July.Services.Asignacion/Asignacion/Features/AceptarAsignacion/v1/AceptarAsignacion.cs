using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Models;
using July.Services.Shared.Asignacion;

namespace July.Services.Asignacion.Features.AceptarAsignacion.V1;

public sealed record AceptarAsignacionComando(Guid IdLead, Guid IdAsesor) : ICommand<AsignacionDto>;

/// <summary>CU-08 flujo 3, pasos 18 y 19. Solo el asesor asignado y dentro del plazo.</summary>
public sealed class AceptarAsignacionManejador(
    IAsignacionRepositorio asignaciones,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<AceptarAsignacionComando, AsignacionDto>
{
    private const int Intentos = 3;

    public async Task<Result<AsignacionDto>> HandleAsync(
        AceptarAsignacionComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Intentos; intento++)
        {
            asignaciones.Olvidar();
            var asignacion = await asignaciones.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
            if (asignacion is null || comando.IdAsesor == Guid.Empty || asignacion.IdAsesor != comando.IdAsesor)
            {
                return Error.NoEncontrado("MS12.ASIGNACION_NO_ENCONTRADA", "No tiene ese lead asignado.");
            }

            if (asignacion.Estado == EstadoAsignacion.EnGestion)
            {
                return AsignacionDto.De(asignacion);
            }

            var ahora = reloj.GetUtcNow();
            if (!asignacion.Aceptar(ahora))
            {
                return Error.Conflicto(
                    "MS12.ASIGNACION_NO_ACEPTABLE",
                    "El plazo venció o el lead ya no espera aceptación."
                );
            }

            await publicador
                .PublishAsync(
                    new AsignacionAceptada(asignacion.IdLead, asignacion.IdConversacion!.Value, comando.IdAsesor)
                    {
                        FechaAsignacion = asignacion.FechaAsignacion,
                        IdRegla = asignacion.IdRegla,
                        OcurridoEn = ahora,
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await asignaciones.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return AsignacionDto.De(asignacion);
            }
        }

        return Error.Conflicto("MS12.ASIGNACION_CAMBIO", "La asignación cambió; vuelva a intentarlo.");
    }
}
