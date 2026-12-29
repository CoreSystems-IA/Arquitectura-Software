using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Leads.Dtos.V1;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Leads.Features.ConsultarLeads.V1;

/// <summary><c>SoloAsesor</c> con valor: quien pregunta es un asesor y solo ve sus leads.</summary>
public sealed record ObtenerLeadConsulta(Guid IdLead, Guid? SoloAsesor) : IQuery<LeadDetalleDto>;

public sealed record ListarLeadsConsulta(EstadoLead? Estado, Guid? IdAsesor, Guid? DespuesDe)
    : IQuery<IReadOnlyList<LeadDetalleDto>>;

public sealed class ObtenerLeadManejador(ILeadRepositorio repositorio)
    : IQueryHandler<ObtenerLeadConsulta, LeadDetalleDto>
{
    public async Task<Result<LeadDetalleDto>> HandleAsync(ObtenerLeadConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var lead = await repositorio.ObtenerAsync(consulta.IdLead, cancelacion).ConfigureAwait(false);

        // El de otro asesor es «no existe»: no confirma que el identificador sea válido.
        return lead is null || (consulta.SoloAsesor is { } asesor && lead.IdAsesor != asesor)
            ? Errores.NoEncontrado
            : LeadDetalleDto.De(lead);
    }
}

public sealed class ListarLeadsManejador(ILeadRepositorio repositorio)
    : IQueryHandler<ListarLeadsConsulta, IReadOnlyList<LeadDetalleDto>>
{
    public const int Pagina = 100;

    public async Task<Result<IReadOnlyList<LeadDetalleDto>>> HandleAsync(
        ListarLeadsConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var leads = await repositorio
            .ListarAsync(consulta.Estado, consulta.IdAsesor, consulta.DespuesDe, Pagina, cancelacion)
            .ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<LeadDetalleDto>>(leads.Select(LeadDetalleDto.De).ToList());
    }
}
