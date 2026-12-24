using July.Services.Shared.Enumeraciones;

namespace July.Services.Agenda.Models;

/// <summary>CLS-01 <c>Cita</c>. El recordatorio y ATENDIDA son del flujo 3 (SCRUM-46).</summary>
public sealed class Cita
{
    private Cita() { }

    public Guid IdCita { get; private set; }

    public Guid IdLead { get; private set; }

    public string Agencia { get; private set; } = string.Empty;

    public DateTimeOffset FechaHora { get; private set; }

    public EstadoCita Estado { get; private set; }

    public DateTimeOffset ReservadaEn { get; private set; }

    /// <summary>Token de concurrencia.</summary>
    public int Version { get; private set; }

    public static Cita Reservar(Guid idCita, Guid lead, string agencia, DateTimeOffset fechaHora, DateTimeOffset ahora)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agencia);
        if (idCita == Guid.Empty || lead == Guid.Empty)
        {
            throw new ArgumentException("La cita y el lead necesitan identificador.");
        }

        return new Cita
        {
            IdCita = idCita,
            IdLead = lead,
            Agencia = agencia,
            FechaHora = fechaHora.ToUniversalTime(),
            Estado = EstadoCita.Reservada,
            ReservadaEn = ahora,
        };
    }

    /// <summary>El mismo horario no cambia nada.</summary>
    public void Reprogramar(DateTimeOffset fechaHora)
    {
        if (fechaHora == FechaHora)
        {
            return;
        }

        (FechaHora, Estado) = (fechaHora.ToUniversalTime(), EstadoCita.Reprogramada);
        Version++;
    }

    /// <summary>Solo CONFIRMADA por ahora; repetir no cambia nada.</summary>
    public void ActualizarEstado(EstadoCita estado)
    {
        if (estado != EstadoCita.Confirmada)
        {
            throw new ArgumentOutOfRangeException(nameof(estado), estado, "Aquí la cita solo se confirma.");
        }

        if (Estado == estado)
        {
            return;
        }

        Estado = estado;
        Version++;
    }
}
