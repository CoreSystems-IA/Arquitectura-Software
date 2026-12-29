using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Dtos.V1;

namespace July.Services.Entrega.Features.ConsultarRegla.V1;

public sealed record ObtenerReglaVigenteConsulta : IQuery<ReglaDto>;

/// <summary>CU-08 flujo 3, pasos 1 y 2. MS-12 lee de aquí <c>maxReactivaciones</c>.</summary>
public sealed class ObtenerReglaVigenteManejador(IReglaRepositorio reglas)
    : IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto>
{
    public async Task<Result<ReglaDto>> HandleAsync(ObtenerReglaVigenteConsulta consulta, CancellationToken cancelacion)
    {
        var regla = await reglas.VigenteAsync(cancelacion).ConfigureAwait(false);
        return regla is null
            ? Error.NoEncontrado("MS11.SIN_REGLA", "No hay criterios de prioridad vigentes.")
            : ReglaDto.De(regla);
    }
}
