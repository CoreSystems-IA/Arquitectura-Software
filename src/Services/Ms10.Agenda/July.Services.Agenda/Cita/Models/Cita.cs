using July.Services.Shared.Enumeraciones;

namespace July.Services.Agenda.Models;

/// <summary>CLS-01 <c>Cita</c>. ATENDIDA es de SCRUM-46.</summary>
public sealed class Cita
{
    private Cita() { }

    public Guid IdCita { get; private set; }

    public Guid IdLead { get; private set; }

    public string Agencia { get; private set; } = string.Empty;

    public DateTimeOffset FechaHora { get; private set; }

    public EstadoCita Estado { get; private set; }

    public DateTimeOffset ReservadaEn { get; private set; }

    /// <summary>La que programó el asesor (paso 26).</summary>
    public DateTimeOffset? FechaRecordatorio { get; private set; }

    public DateTimeOffset? RecordatorioEnviadoEn { get; private set; }

    /// <summary>Cuándo le toca al trabajo; <c>null</c> si no hay ciclo pendiente.</summary>
    public DateTimeOffset? ProximoAvisoEn { get; private set; }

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
        (FechaRecordatorio, RecordatorioEnviadoEn, ProximoAvisoEn) = (null, null, null);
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
        ProximoAvisoEn = null;
        Version++;
    }

    /// <summary>
    /// CLS-01 <c>programarRecordatorio</c>. <c>false</c> si la fecha no es futura y anterior a la cita, o la cita
    /// ya se atendió o confirmó. La misma fecha no rearma el ciclo.
    /// </summary>
    public bool ProgramarRecordatorio(DateTimeOffset fecha, DateTimeOffset ahora)
    {
        if (Estado is EstadoCita.Atendida or EstadoCita.Confirmada || fecha <= ahora || fecha >= FechaHora)
        {
            return false;
        }

        if (fecha != FechaRecordatorio)
        {
            (FechaRecordatorio, RecordatorioEnviadoEn) = (fecha.ToUniversalTime(), null);
            ProximoAvisoEn = FechaRecordatorio;
            Version++;
        }

        return true;
    }

    /// <summary>
    /// Lo que toca avisar ahora: <c>false</c> el recordatorio (paso 28), <c>true</c> la falta de respuesta (32e) y
    /// <c>null</c> nada. Se repite cada <paramref name="plazo"/> hasta que se confirme o llegue la cita.
    /// </summary>
    public bool? Vencer(DateTimeOffset ahora, TimeSpan plazo)
    {
        if (ProximoAvisoEn is not { } toca || toca > ahora)
        {
            return null;
        }

        Version++;
        if (FechaHora <= ahora)
        {
            ProximoAvisoEn = null;
            return null;
        }

        var sinRespuesta = RecordatorioEnviadoEn is not null;
        RecordatorioEnviadoEn ??= ahora;
        ProximoAvisoEn = ahora + plazo < FechaHora ? ahora + plazo : null;
        return sinRespuesta;
    }
}
