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

/// <summary>El Personal de agencia registró la atención (paso 37).</summary>
public sealed record CitaAtendida(
    Guid IdCita,
    Guid IdLead,
    string Agencia,
    DateTimeOffset FechaHora,
    Guid IdColaborador
) : IntegrationEvent
{
    public const string Clave = "ms10.cita-atendida";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>Llegó la fecha del recordatorio que programó el asesor (paso 28).</summary>
public sealed record RecordatorioVencido(Guid IdCita, Guid IdLead, string Agencia, DateTimeOffset FechaHora)
    : IntegrationEvent
{
    public const string Clave = "ms10.recordatorio-vencido";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>Pasó el plazo de respuesta y la cita sigue sin confirmar (paso 32e).</summary>
public sealed record RecordatorioSinRespuesta(Guid IdCita, Guid IdLead, string Agencia, DateTimeOffset FechaHora)
    : IntegrationEvent
{
    public const string Clave = "ms10.recordatorio-sin-respuesta";

    public override string ClaveEnrutamiento => Clave;
}
