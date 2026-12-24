using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Leads;

// Eventos de MS-05 (src/Contracts/asyncapi/ms05-leads). Sin la necesidad (texto libre) ni el número de seguimiento.
public sealed record LeadRegistrado(Guid IdLead, Guid IdProspecto, Guid IdConversacion, string Linea, EstadoLead Estado)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms05.lead-registrado";
}

/// <summary>Activa MS-11.</summary>
public sealed record LeadPrecalificado(
    Guid IdLead,
    Guid IdProspecto,
    Guid IdConversacion,
    string Linea,
    ResultadoPrecalificacion Resultado
) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms05.lead-precalificado";
}
