using July.BuildingBlocks.Core.Messaging;

namespace July.Services.Shared.Solicitudes;

/// <summary>El prospecto confirmó su solicitud (src/Contracts/asyncapi/ms06-solicitud). Sin datos personales.</summary>
public sealed record SolicitudConfirmada(Guid IdSolicitud, Guid IdLead, Guid IdProspecto, string Linea)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms06.solicitud-confirmada";
}
