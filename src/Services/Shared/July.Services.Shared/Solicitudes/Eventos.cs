using July.BuildingBlocks.Core.Messaging;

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
