using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;

namespace July.Services.Conversaciones.Features.ObtenerPlantillasVigentes.V1;

public sealed record ObtenerPlantillasVigentesConsulta : IQuery<IReadOnlyList<PlantillaDto>>;

/// <summary><c>Colaborador.consultarPublicacion()</c> del guion y el menú.</summary>
public sealed class ObtenerPlantillasVigentesManejador(IPlantillaRepositorio plantillas)
    : IQueryHandler<ObtenerPlantillasVigentesConsulta, IReadOnlyList<PlantillaDto>>
{
    public async Task<Result<IReadOnlyList<PlantillaDto>>> HandleAsync(
        ObtenerPlantillasVigentesConsulta consulta,
        CancellationToken cancelacion
    )
    {
        var vigentes = await plantillas.VigentesAsync(cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<PlantillaDto>>([.. vigentes.Select(PlantillaDto.De)]);
    }
}
