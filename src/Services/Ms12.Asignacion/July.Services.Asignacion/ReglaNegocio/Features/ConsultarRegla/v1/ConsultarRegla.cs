using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;

namespace July.Services.Asignacion.Features.ConsultarRegla.V1;

public sealed record ObtenerReglaVigenteConsulta : IQuery<ReglaDto>;

/// <summary>CU-08 flujo 3, pasos 13 y 14.</summary>
public sealed class ObtenerReglaVigenteManejador(IReglaRepositorio reglas)
    : IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto>
{
    public async Task<Result<ReglaDto>> HandleAsync(ObtenerReglaVigenteConsulta consulta, CancellationToken cancelacion)
    {
        var regla = await reglas.VigenteAsync(cancelacion).ConfigureAwait(false);
        return regla is null
            ? Error.NoEncontrado("MS12.SIN_REGLA", "No hay reglas de enrutamiento vigentes.")
            : ReglaDto.De(regla);
    }
}
