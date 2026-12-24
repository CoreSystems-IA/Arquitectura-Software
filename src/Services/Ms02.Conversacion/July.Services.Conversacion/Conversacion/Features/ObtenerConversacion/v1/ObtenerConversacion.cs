using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features.ObtenerConversacion.V1;

public sealed record ObtenerConversacionConsulta(Guid IdConversacion, Guid IdAsesor) : IQuery<ConversacionDto>;

/// <summary>Solo la ve un asesor si espera a uno (1·26f) o si es suya; si no, no existe para él.</summary>
public sealed class ObtenerConversacionManejador(IConversacionRepositorio conversaciones)
    : IQueryHandler<ObtenerConversacionConsulta, ConversacionDto>
{
    public async Task<Result<ConversacionDto>> HandleAsync(
        ObtenerConversacionConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var c = await conversaciones
            .ObtenerConHistorialAsync(consulta.IdConversacion, cancelacion)
            .ConfigureAwait(false);
        var visible =
            c is not null
            && (
                c.IdAsesorAsignado == consulta.IdAsesor
                || (c.Estado == EstadoConversacion.Activa && c.UltimoPaso == Pasos.Derivada)
            );
        return visible ? ConversacionDto.De(c!) : Errores.NoEncontrada;
    }
}
