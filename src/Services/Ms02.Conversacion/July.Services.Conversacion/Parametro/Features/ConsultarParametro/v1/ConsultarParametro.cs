using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;

namespace July.Services.Conversaciones.Features.ConsultarParametro.V1;

public sealed record ConsultarParametroConsulta(string Clave) : IQuery<ParametroConsultaDto>;

/// <summary><c>consultarConocimiento(clave)</c> (CU-08 flujo 2, pasos 1p a 4p).</summary>
public sealed class ConsultarParametroManejador(IParametroRepositorio parametros)
    : IQueryHandler<ConsultarParametroConsulta, ParametroConsultaDto>
{
    public async Task<Result<ParametroConsultaDto>> HandleAsync(
        ConsultarParametroConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var vigente = await parametros.BuscarVigenteAsync(consulta.Clave, cancelacion).ConfigureAwait(false);
        var pendientes = await parametros.PendientesAsync(consulta.Clave, cancelacion).ConfigureAwait(false);
        return new ParametroConsultaDto(
            vigente is null ? null : ParametroDto.De(vigente),
            [.. pendientes.Select(ParametroDto.De)]
        );
    }
}
