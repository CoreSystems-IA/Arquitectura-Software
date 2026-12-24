using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Prospectos;

// Eventos de MS-04 (src/Contracts/asyncapi/ms04-prospectos). Nunca llevan datos personales.
public sealed record ConsentimientoAceptado(Guid IdProspecto, string VersionAviso, TipoCanal Canal) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms04.consentimiento-aceptado";
}

public sealed record ConsentimientoRetirado(Guid IdProspecto, string VersionAviso, TipoCanal Canal) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms04.consentimiento-retirado";
}

public sealed record SocioReconocido(Guid IdProspecto, CondicionSocio CondicionSocio, DateOnly? FechaIngresoSocio)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms04.socio-reconocido";
}

public sealed record IdentidadValidada(Guid IdProspecto) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms04.identidad-validada";
}
