using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Solicitudes;

/// <summary>El prospecto confirmó su solicitud (src/Contracts/asyncapi/ms06-solicitud). Sin datos personales.</summary>
public sealed record SolicitudConfirmada(Guid IdSolicitud, Guid IdLead, Guid IdProspecto, string Linea)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms06.solicitud-confirmada";
}

/// <summary>El prospecto eligió un escenario de MS-07 (src/Contracts/asyncapi/ms06-solicitud).</summary>
public sealed record EscenarioElegido(Guid IdSolicitud, Guid IdLead, Guid IdSimulacion) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms06.escenario-elegido";
}

/// <summary>La solicitud pasó al Comité de crédito (paso 43).</summary>
public sealed record SolicitudEnResolucion(Guid IdSolicitud, Guid IdLead, Guid IdColaborador) : IntegrationEvent
{
    public const string Clave = "ms06.solicitud-en-resolucion";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>El Comité resolvió: APROBADA o NEGADA (paso 47).</summary>
public sealed record SolicitudResuelta(Guid IdSolicitud, Guid IdLead, EstadoSolicitud Estado, Guid IdColaborador)
    : IntegrationEvent
{
    public const string Clave = "ms06.solicitud-resuelta";

    public override string ClaveEnrutamiento => Clave;
}
