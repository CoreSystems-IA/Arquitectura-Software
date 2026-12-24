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
