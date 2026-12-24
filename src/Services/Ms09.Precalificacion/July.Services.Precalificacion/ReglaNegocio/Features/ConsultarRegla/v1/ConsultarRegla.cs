using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Dtos.V1;

namespace July.Services.Precalificaciones.Features.ConsultarRegla.V1;

public sealed record ObtenerReglaVigenteConsulta : IQuery<ReglaDto>;

/// <summary>CU-08 flujo 2, pasos 64 y 65.</summary>
public sealed class ObtenerReglaVigenteManejador(IReglaRepositorio reglas)
    : IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto>
{
    public async Task<Result<ReglaDto>> HandleAsync(ObtenerReglaVigenteConsulta consulta, CancellationToken cancelacion)
    {
        var regla = await reglas.VigenteAsync(cancelacion).ConfigureAwait(false);
        return regla is null
            ? Error.NoEncontrado("MS09.SIN_REGLA", "No hay reglas de precalificación vigentes.")
            : ReglaDto.De(regla);
    }
}
