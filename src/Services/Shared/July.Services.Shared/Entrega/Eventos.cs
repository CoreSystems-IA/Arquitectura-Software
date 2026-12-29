using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Entrega;

// Eventos de MS-11 (src/Contracts/asyncapi/ms11-entrega). Sin datos personales: la ficha se lee por API.

/// <summary>Se armó o se rehízo la ficha del lead (CU-08 flujo 3, pasos 5 y 6).</summary>
public sealed record FichaGenerada(Guid IdLead, Guid IdProspecto, Guid IdConversacion, string Linea) : IntegrationEvent
{
    public const string Clave = "ms11.ficha-generada";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>La prioridad del lead y la regla que la dio (pasos 3 y 4). Sin regla publicada no se publica.</summary>
public sealed record PrioridadCalculada(Guid IdLead, Prioridad Prioridad, Guid IdRegla) : IntegrationEvent
{
    public const string Clave = "ms11.prioridad-calculada";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>El lead llegó al CRM. <c>IdCrm</c> es <c>null</c> si ese registro ya es de otro lead.</summary>
public sealed record LeadSincronizado(
    Guid IdLead,
    Guid IdProspecto,
    Guid IdConversacion,
    string Linea,
    EstadoLead Estado
) : IntegrationEvent
{
    public const string Clave = "ms11.lead-sincronizado";

    public string? IdCrm { get; init; }

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>Se agotaron los reintentos contra el CRM.</summary>
public sealed record SincronizacionFallida(
    Guid IdLead,
    Guid IdProspecto,
    Guid IdConversacion,
    string Linea,
    EstadoLead Estado
) : IntegrationEvent
{
    public const string Clave = "ms11.sincronizacion-fallida";

    public override string ClaveEnrutamiento => Clave;
}
