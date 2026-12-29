using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Features.ProcesarAsignacion.V1;
using July.Services.Asignacion.Models;

namespace July.Services.Asignacion.Features.ReasignarLead.V1;

/// <summary>El asesor que el jefe ve y quiere reemplazar; vacío si el lead está sin asesor.</summary>
public sealed record ReasignarPeticion(Guid? IdAsesorActual);

public sealed record ReasignarLeadComando(Guid IdLead, Guid? IdAsesorActual) : ICommand<AsignacionDto>;

/// <summary>El Jefe comercial reasigna a mano, con las mismas reglas. Sin candidato no cambia nada.</summary>
public sealed class ReasignarLeadManejador(
    IAsignacionRepositorio asignaciones,
    IReglaRepositorio reglas,
    Asignador asignador,
    TimeProvider reloj
) : ICommandHandler<ReasignarLeadComando, AsignacionDto>
{
    public async Task<Result<AsignacionDto>> HandleAsync(ReasignarLeadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < ProcesarAsignacionManejador.Intentos; intento++)
        {
            asignaciones.Olvidar();
            var asignacion = await asignaciones.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
            if (asignacion is null)
            {
                return Error.NoEncontrado("MS12.ASIGNACION_NO_ENCONTRADA", "El lead no está en asignación.");
            }

            if (asignacion.Estado is EstadoAsignacion.Cerrado or EstadoAsignacion.EnEspera)
            {
                return Error.Conflicto("MS12.ASIGNACION_NO_REASIGNABLE", "El lead está cerrado o aún en espera.");
            }

            // Repetir la petición no vuelve a mover el lead.
            if (asignacion.IdAsesor != comando.IdAsesorActual)
            {
                return AsignacionDto.De(asignacion);
            }

            if (await reglas.VigenteAsync(cancelacion).ConfigureAwait(false) is not { } regla)
            {
                return Error.Conflicto("MS12.SIN_REGLA", "No hay reglas de enrutamiento vigentes.");
            }

            if (!await asignador.AsignarAsync(asignacion, regla, reloj.GetUtcNow(), cancelacion).ConfigureAwait(false))
            {
                return Error.Conflicto("MS12.SIN_CANDIDATO", "No hay otro asesor disponible con cupo.");
            }

            if (await asignaciones.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return AsignacionDto.De(asignacion);
            }
        }

        return Error.Conflicto("MS12.ASIGNACION_CAMBIO", "La asignación cambió; vuelva a intentarlo.");
    }
}
