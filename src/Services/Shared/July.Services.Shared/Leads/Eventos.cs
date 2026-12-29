using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Leads;

// Eventos de MS-05 (src/Contracts/asyncapi/ms05-leads). Sin la necesidad (texto libre) ni el número de seguimiento.
public sealed record LeadRegistrado(Guid IdLead, Guid IdProspecto, Guid IdConversacion, string Linea, EstadoLead Estado)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms05.lead-registrado";
}

/// <summary>
/// Activa MS-11. Los campos opcionales son lo que MS-05 ya recibe de MS-09: la ficha no depende de que MS-06 lo
/// haya guardado. Un mensaje anterior, sin ellos, se sigue leyendo.
/// </summary>
public sealed record LeadPrecalificado(
    Guid IdLead,
    Guid IdProspecto,
    Guid IdConversacion,
    string Linea,
    ResultadoPrecalificacion Resultado
) : IntegrationEvent
{
    public const string Clave = "ms05.lead-precalificado";

    public Guid? IdSolicitud { get; init; }

    public Guid? IdSimulacion { get; init; }

    public decimal? CapacidadPago { get; init; }

    public bool? ResultadoCondicionado { get; init; }

    public IReadOnlyList<string>? Factores { get; init; }

    public string? NumeroCasoRevision { get; init; }

    public string? VersionReglas { get; init; }

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>MS-05 guardó el asesor que decidió MS-12 (paso 15 o 19d).</summary>
public sealed record LeadAsignado(
    Guid IdLead,
    Guid IdProspecto,
    Guid IdConversacion,
    Guid IdAsesor,
    Guid IdRegla,
    DateTimeOffset FechaAsignacion
) : IntegrationEvent
{
    public const string Clave = "ms05.lead-asignado";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>El lead terminó como DESEMBOLSADO o PERDIDO (paso 51). Lo publica MS-05; nunca lleva el motivo.</summary>
public sealed record LeadCerrado(Guid IdLead, Guid IdConversacion, Guid IdProspecto, Guid IdAsesor, EstadoLead Estado)
    : IntegrationEvent
{
    public const string Clave = "ms05.lead-cerrado";

    public override string ClaveEnrutamiento => Clave;
}
