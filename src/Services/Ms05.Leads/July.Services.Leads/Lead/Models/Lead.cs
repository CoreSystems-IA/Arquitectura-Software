using System.Security.Cryptography;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Leads.Models;

/// <summary>CLS-01 <c>Lead</c>. Solo MS-05 lo escribe.</summary>
public sealed class Lead
{
    public const int LargoLinea = 20;
    public const int LargoNecesidad = 2000;
    public const int LargoNumero = 20;
    public const int LargoMotivo = 300;

    // Sin 0/O ni 1/I/L: el prospecto dicta o copia el número.
    private const string Alfabeto = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    private Lead() { }

    public Guid IdLead { get; private set; }

    public string NumeroSeguimiento { get; private set; } = string.Empty;

    public Guid IdProspecto { get; private set; }

    public Guid IdConversacion { get; private set; }

    public string LineaCodigo { get; private set; } = string.Empty;

    public string Necesidad { get; private set; } = string.Empty;

    public EstadoLead Estado { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

    /// <summary>La calcula MS-11; aquí solo se guarda, con la regla que la dio.</summary>
    public Prioridad? Prioridad { get; private set; }

    public Guid? IdReglaPrioridad { get; private set; }

    /// <summary>No está en DAT-02: con ella un evento de prioridad viejo no pisa uno nuevo.</summary>
    public DateTimeOffset? PrioridadEn { get; private set; }

    public Guid? IdAsesor { get; private set; }

    public DateTimeOffset? FechaAsignacion { get; private set; }

    public Guid? IdReglaEnrutamiento { get; private set; }

    /// <summary>CLS-01 <c>intentosReactivacion</c>; los cuenta MS-12.</summary>
    public int IntentosReactivacion { get; private set; }

    /// <summary><c>idCRM</c> de DAT-02.</summary>
    public string? IdCrm { get; private set; }

    public DateTimeOffset? CrmSincronizadoEn { get; private set; }

    /// <summary>No está en DAT-02: MS-05 anota que el Comité aprobó la solicitud.</summary>
    public bool SolicitudAprobada { get; private set; }

    /// <summary>Obligatorio en PERDIDO (PC-15). Nunca sale en eventos ni avisos.</summary>
    public string? MotivoCierre { get; private set; }

    /// <summary>CLS-01 <c>registrar</c>: las referencias a otros servicios son su identificador (DAT-01 7.5).</summary>
    public static Lead Registrar(Guid idProspecto, Guid idConversacion, string linea, string necesidad)
    {
        if (idProspecto == Guid.Empty)
        {
            throw new ArgumentException("Falta el prospecto.", nameof(idProspecto));
        }

        if (idConversacion == Guid.Empty)
        {
            throw new ArgumentException("Falta la conversación.", nameof(idConversacion));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(linea);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(linea.Length, LargoLinea, nameof(linea));
        ArgumentException.ThrowIfNullOrWhiteSpace(necesidad);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(necesidad.Length, LargoNecesidad, nameof(necesidad));

        return new Lead
        {
            IdLead = Guid.CreateVersion7(),
            NumeroSeguimiento = "PJL-" + RandomNumberGenerator.GetString(Alfabeto, 8),
            IdProspecto = idProspecto,
            IdConversacion = idConversacion,
            LineaCodigo = linea,
            Necesidad = necesidad,
            Estado = EstadoLead.Nuevo,
            FechaRegistro = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Lo que decidió MS-11. <c>false</c> si ya hay una decisión igual o más nueva.</summary>
    public bool RegistrarPrioridad(Prioridad prioridad, Guid idRegla, DateTimeOffset calculadaEn)
    {
        if (calculadaEn <= PrioridadEn)
        {
            return false;
        }

        (Prioridad, IdReglaPrioridad, PrioridadEn) = (prioridad, idRegla, calculadaEn);
        return true;
    }

    /// <summary>CLS-01 <c>vincularCRM</c> (paso 11). <c>false</c> si el envío es más viejo que el guardado.</summary>
    public bool VincularCrm(string idCrm, DateTimeOffset sincronizadoEn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idCrm);
        if (sincronizadoEn <= CrmSincronizadoEn)
        {
            return false;
        }

        (IdCrm, CrmSincronizadoEn) = (idCrm, sincronizadoEn);
        return true;
    }

    /// <summary>
    /// Lo que decidió MS-12 (pasos 15 y 19d): guarda asesor, regla y fecha y deja el lead ASIGNADO. <c>false</c> si
    /// es más viejo que lo guardado o el lead ya está cerrado.
    /// </summary>
    public bool RegistrarAsesor(Guid idAsesor, Guid idRegla, DateTimeOffset fechaAsignacion)
    {
        if (fechaAsignacion <= FechaAsignacion || Cerrado)
        {
            return false;
        }

        (IdAsesor, IdReglaEnrutamiento, FechaAsignacion) = (idAsesor, idRegla, fechaAsignacion);
        Estado = EstadoLead.Asignado;
        return true;
    }

    /// <summary>
    /// CLS-01 <c>aceptarAsignacion</c> (paso 19). <c>false</c> si la asignación aceptada ya no es la guardada.
    /// </summary>
    public bool AceptarAsignacion(Guid idAsesor, DateTimeOffset? fechaAsignacion)
    {
        if (Cerrado || idAsesor != IdAsesor || (fechaAsignacion is { } f && f != FechaAsignacion))
        {
            return false;
        }

        Estado = EstadoLead.EnGestion;
        return true;
    }

    /// <summary>Flujo 2, paso 2: NUEVO pasa a EN_CAPTURA. <c>false</c> si ya estaba o iba más adelante.</summary>
    public bool IniciarCaptura()
    {
        if (Estado != EstadoLead.Nuevo)
        {
            return false;
        }

        Estado = EstadoLead.EnCaptura;
        return true;
    }

    /// <summary>CLS-01 <c>elegirLinea</c> (pasos 58 y 59, A8). <c>false</c> si el lead ya no la admite.</summary>
    public bool ElegirLinea(string linea)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linea);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(linea.Length, LargoLinea, nameof(linea));
        if (!AdmiteLinea)
        {
            return false;
        }

        LineaCodigo = linea;
        return true;
    }

    public bool AdmiteLinea => Estado is EstadoLead.Nuevo or EstadoLead.EnCaptura or EstadoLead.Precalificado;

    /// <summary>
    /// No está en CLS-01, que atribuye el cambio a <c>SolicitudCredito.precalificar()</c>. Un lead ya asignado
    /// admite la nueva simulación sin retroceder de estado; uno cerrado devuelve <c>false</c>.
    /// </summary>
    public bool Precalificar()
    {
        if (Cerrado)
        {
            return false;
        }

        if (AdmiteLinea)
        {
            Estado = EstadoLead.Precalificado;
        }

        return true;
    }

    /// <summary>CLS-01 <c>reactivar</c> (paso 33e). <c>false</c> si el intento ya estaba anotado.</summary>
    public bool Reactivar(int intento)
    {
        if (intento <= IntentosReactivacion)
        {
            return false;
        }

        IntentosReactivacion = intento;
        return true;
    }

    /// <summary>El Comité aprobó la solicitud (paso 47). <c>false</c> si ya estaba anotado.</summary>
    public bool RegistrarAprobacion()
    {
        if (SolicitudAprobada)
        {
            return false;
        }

        SolicitudAprobada = true;
        return true;
    }

    /// <summary>
    /// CLS-01 <c>actualizarEstado</c> (paso 51): EN_GESTION termina en DESEMBOLSADO o PERDIDO, este con motivo.
    /// </summary>
    public void ActualizarEstado(EstadoLead estado, string? motivo)
    {
        if (estado is not (EstadoLead.Desembolsado or EstadoLead.Perdido))
        {
            throw new ArgumentOutOfRangeException(nameof(estado), estado, "El lead solo se cierra.");
        }

        if (Estado != EstadoLead.EnGestion)
        {
            throw new InvalidOperationException("Solo se cierra un lead en gestión.");
        }

        if (estado == EstadoLead.Perdido)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(motivo);
        }
        else if (!SolicitudAprobada)
        {
            throw new InvalidOperationException("El Comité de crédito no ha aprobado la solicitud.");
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(motivo?.Length ?? 0, LargoMotivo, nameof(motivo));
        (Estado, MotivoCierre) = (estado, motivo);
    }

    public bool Cerrado => Estado is EstadoLead.Desembolsado or EstadoLead.Perdido;
}
