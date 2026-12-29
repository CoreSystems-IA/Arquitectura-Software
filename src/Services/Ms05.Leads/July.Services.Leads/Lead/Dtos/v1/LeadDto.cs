using July.Services.Leads.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Leads.Dtos.V1;

public sealed record LeadDto(Guid IdLead, string NumeroSeguimiento, EstadoLead Estado)
{
    public static LeadDto De(Lead lead)
    {
        ArgumentNullException.ThrowIfNull(lead);
        return new(lead.IdLead, lead.NumeroSeguimiento, lead.Estado);
    }
}

/// <summary>Todo el lead: lo leen MS-11, MS-12, el BFF y el panel.</summary>
public sealed record LeadDetalleDto(
    Guid IdLead,
    string NumeroSeguimiento,
    Guid IdProspecto,
    Guid IdConversacion,
    string Linea,
    string Necesidad,
    EstadoLead Estado,
    Prioridad? Prioridad,
    Guid? IdReglaPrioridad,
    Guid? IdAsesor,
    DateTimeOffset? FechaAsignacion,
    DateTimeOffset FechaRegistro,
    string? IdCrm,
    DateTimeOffset? CrmSincronizadoEn,
    string? MotivoCierre
)
{
    public static LeadDetalleDto De(Lead lead)
    {
        ArgumentNullException.ThrowIfNull(lead);
        return new(
            lead.IdLead,
            lead.NumeroSeguimiento,
            lead.IdProspecto,
            lead.IdConversacion,
            lead.LineaCodigo,
            lead.Necesidad,
            lead.Estado,
            lead.Prioridad,
            lead.IdReglaPrioridad,
            lead.IdAsesor,
            lead.FechaAsignacion,
            lead.FechaRegistro,
            lead.IdCrm,
            lead.CrmSincronizadoEn,
            lead.MotivoCierre
        );
    }
}
