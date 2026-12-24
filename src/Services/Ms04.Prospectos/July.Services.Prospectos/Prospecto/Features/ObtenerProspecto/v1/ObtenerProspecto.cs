using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Dtos.V1;

namespace July.Services.Prospectos.Features.ObtenerProspecto.V1;

public sealed record ObtenerProspectoConsulta(Guid IdProspecto) : IQuery<ProspectoDto>;

/// <summary>Lo leen MS-02, MS-06 (identidad) y MS-09 (edad, actividad y condición de socio). No es un paso de CU-08.</summary>
public sealed class ObtenerProspectoManejador(IProspectoRepositorio repositorio)
    : IQueryHandler<ObtenerProspectoConsulta, ProspectoDto>
{
    public async Task<Result<ProspectoDto>> HandleAsync(
        ObtenerProspectoConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var prospecto = await repositorio.ObtenerAsync(consulta.IdProspecto, cancelacion).ConfigureAwait(false);
        return prospecto is null ? Errores.NoEncontrado : ProspectoDto.De(prospecto);
    }
}
