using July.BuildingBlocks.Core.Messaging;

namespace July.Services.Shared.Agenda;

/// <summary>Se reservó una cita (src/Contracts/asyncapi/ms10-agenda).</summary>
public sealed record CitaReservada(Guid IdCita, Guid IdLead, string Agencia, DateTimeOffset FechaHora)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms10.cita-reservada";
}

public sealed record CitaReprogramada(Guid IdCita, Guid IdLead, string Agencia, DateTimeOffset FechaHora)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms10.cita-reprogramada";
}

public sealed record CitaConfirmada(Guid IdCita, Guid IdLead, string Agencia, DateTimeOffset FechaHora)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms10.cita-confirmada";
}
