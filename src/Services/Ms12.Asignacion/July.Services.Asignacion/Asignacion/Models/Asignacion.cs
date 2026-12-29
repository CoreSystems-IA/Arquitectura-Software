using System.Text.Json.Serialization;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.Models;

[JsonConverter(typeof(ValorClsJson))]
public enum EstadoAsignacion
{
    [ValorCls("EN_ESPERA")]
    EnEspera,

    [ValorCls("SIN_ASESOR")]
    SinAsesor,

    [ValorCls("ASIGNADO")]
    Asignado,

    [ValorCls("EN_GESTION")]
    EnGestion,

    [ValorCls("CERRADO")]
    Cerrado,
}

/// <summary>Un asesor disponible que atiende la línea, con los leads que ya tiene.</summary>
public sealed record Candidato(Guid IdAsesor, string? Agencia, int Carga);

/// <summary>
/// La asignación de un lead (no está en DAT-02). La crea cualquiera de sus eventos, que llegan en cualquier
/// orden; solo se asigna cuando MS-11 ya la activó y se conoce la línea.
/// </summary>
public sealed class Asignacion
{
    public const int LargoLinea = 20;
    public const int LargoAgencia = 10;

    /// <summary>Cada cuánto se vuelve a buscar asesor.</summary>
    public static readonly TimeSpan Reintento = TimeSpan.FromMinutes(1);

    private Asignacion() { }

    public Guid IdLead { get; private set; }

    public Guid? IdConversacion { get; private set; }

    public Guid? IdProspecto { get; private set; }

    public string? Linea { get; private set; }

    /// <summary>La de la cita: preferida, no obligatoria.</summary>
    public string? Agencia { get; private set; }

    public DateTimeOffset? CitaEn { get; private set; }

    public EstadoAsignacion Estado { get; private set; }

    public Guid? IdAsesor { get; private set; }

    /// <summary>El que dejó vencer el plazo o fue reemplazado: no se le vuelve a dar.</summary>
    public Guid? IdAsesorAnterior { get; private set; }

    public Guid? IdRegla { get; private set; }

    public DateTimeOffset? FechaAsignacion { get; private set; }

    public DateTimeOffset? VenceEn { get; private set; }

    public DateTimeOffset CreadaEn { get; private set; }

    /// <summary>Cuándo le toca al trabajo; <c>null</c> si no hay nada que hacer.</summary>
    public DateTimeOffset? ProximoIntentoEn { get; private set; }

    /// <summary>Intentos de reactivación ya pedidos (CLS-01 <c>Lead.intentosReactivacion</c>).</summary>
    public int Intentos { get; private set; }

    public bool Agotadas { get; private set; }

    /// <summary>La cita del recordatorio sin respuesta que falta atender.</summary>
    public Guid? IdCita { get; private set; }

    public DateTimeOffset? FechaCita { get; private set; }

    public string? AgenciaCita { get; private set; }

    public DateTimeOffset? SinRespuestaEn { get; private set; }

    /// <summary>Cuándo toca reactivar; <c>null</c> si no hay nada pendiente.</summary>
    public DateTimeOffset? ReactivarEn { get; private set; }

    /// <summary>Sube con cada cambio: entre aceptar y vencer, o entre dos réplicas, solo una escribe.</summary>
    public int Version { get; private set; }

    public static Asignacion Nueva(Guid idLead, DateTimeOffset ahora) =>
        new()
        {
            IdLead = idLead,
            Estado = EstadoAsignacion.EnEspera,
            CreadaEn = ahora,
        };

    /// <summary>Paso 13: el lead ya pasó por el CRM. Uno posterior no reasigna; un estado final lo cierra.</summary>
    public void Activar(
        Guid idConversacion,
        Guid idProspecto,
        string linea,
        EstadoLead estadoLead,
        DateTimeOffset ahora,
        TimeSpan esperaCita
    )
    {
        if (Linea is null)
        {
            (IdConversacion, IdProspecto, Linea, CreadaEn) = (idConversacion, idProspecto, linea, ahora);
            if (Estado == EstadoAsignacion.EnEspera)
            {
                ProximoIntentoEn = Agencia is null ? ahora + esperaCita : ahora;
            }

            Version++;
        }

        if (estadoLead is EstadoLead.Desembolsado or EstadoLead.Perdido)
        {
            Cerrar();
        }
    }

    public void RegistrarCita(string agencia, DateTimeOffset ocurridoEn, DateTimeOffset ahora)
    {
        if (ocurridoEn <= CitaEn)
        {
            return;
        }

        (Agencia, CitaEn) = (agencia, ocurridoEn);
        // Reprogramar o confirmar corta lo pendiente.
        if (SinRespuestaEn <= ocurridoEn)
        {
            ReactivarEn = null;
        }

        if (Estado == EstadoAsignacion.EnEspera && Linea is not null)
        {
            ProximoIntentoEn = ahora;
        }

        Version++;
    }

    public void Cerrar()
    {
        if (Estado == EstadoAsignacion.Cerrado)
        {
            return;
        }

        (Estado, ProximoIntentoEn, ReactivarEn) = (EstadoAsignacion.Cerrado, null, null);
        Version++;
    }

    /// <summary>Paso 32e. Se ignora lo viejo o repetido y lo anterior a la última cita conocida.</summary>
    public void RegistrarSinRespuesta(
        Guid idCita,
        string agencia,
        DateTimeOffset fechaCita,
        DateTimeOffset ocurridoEn,
        DateTimeOffset ahora
    )
    {
        if (Estado == EstadoAsignacion.Cerrado || Agotadas || ocurridoEn <= SinRespuestaEn || ocurridoEn <= CitaEn)
        {
            return;
        }

        (IdCita, AgenciaCita, FechaCita, SinRespuestaEn) = (idCita, agencia, fechaCita, ocurridoEn);
        ReactivarEn = ahora;
        Version++;
    }

    /// <summary>MS-11 no respondió, o aún no se conoce la conversación.</summary>
    public void PosponerReactivacion(DateTimeOffset ahora)
    {
        ReactivarEn = ahora + Reintento;
        Version++;
    }

    /// <summary>
    /// CLS-01 <c>Lead.reactivar</c>: el número del intento, o <c>null</c> si ya no quedan (A6).
    /// </summary>
    public int? Reactivar(int maximo)
    {
        ReactivarEn = null;
        Version++;
        if (Intentos >= maximo)
        {
            Agotadas = true;
            return null;
        }

        return ++Intentos;
    }

    public bool Vencida(DateTimeOffset ahora) => Estado == EstadoAsignacion.Asignado && VenceEn <= ahora;

    /// <summary>Le toca buscar asesor.</summary>
    public bool Pendiente(DateTimeOffset ahora) =>
        Estado is EstadoAsignacion.EnEspera or EstadoAsignacion.SinAsesor && ProximoIntentoEn <= ahora;

    /// <summary>
    /// Pasos 15 y 19d: con cupo y sin el anterior; primero la agencia de la cita, luego la menor carga y, a
    /// igualdad, siempre el mismo. <c>null</c> si nadie sirve.
    /// </summary>
    public Guid? Elegir(ReglaNegocio regla, IEnumerable<Candidato> candidatos)
    {
        ArgumentNullException.ThrowIfNull(regla);
        var excluido = IdAsesor ?? IdAsesorAnterior;
        return candidatos
            .Where(c => c.IdAsesor != excluido && c.Carga < regla.CargaMaxima)
            .OrderBy(c => c.Agencia == Agencia ? 0 : 1)
            .ThenBy(c => c.Carga)
            .ThenBy(c => c.IdAsesor)
            .FirstOrDefault()
            ?.IdAsesor;
    }

    public void Asignar(ReglaNegocio regla, Guid idAsesor, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(regla);
        if (Linea is null || Estado == EstadoAsignacion.Cerrado)
        {
            throw new InvalidOperationException("El lead no se puede asignar.");
        }

        IdAsesorAnterior = IdAsesor ?? IdAsesorAnterior;
        (Estado, IdAsesor, IdRegla) = (EstadoAsignacion.Asignado, idAsesor, regla.IdRegla);
        (FechaAsignacion, VenceEn) = (ahora, ahora + regla.PlazoAtencion);
        ProximoIntentoEn = VenceEn;
        Version++;
    }

    /// <summary><c>true</c> solo la primera vez: el aviso al jefe no se repite en cada reintento.</summary>
    public bool QuedarSinAsesor(DateTimeOffset ahora)
    {
        var primera = Estado != EstadoAsignacion.SinAsesor;
        IdAsesorAnterior = IdAsesor ?? IdAsesorAnterior;
        (Estado, IdAsesor, IdRegla, FechaAsignacion, VenceEn) = (EstadoAsignacion.SinAsesor, null, null, null, null);
        ProximoIntentoEn = ahora + Reintento;
        Version++;
        return primera;
    }

    /// <summary>Paso 19. <c>false</c> si el plazo ya venció o no está esperando aceptación.</summary>
    public bool Aceptar(DateTimeOffset ahora)
    {
        if (Estado != EstadoAsignacion.Asignado || VenceEn <= ahora)
        {
            return false;
        }

        (Estado, ProximoIntentoEn) = (EstadoAsignacion.EnGestion, null);
        Version++;
        return true;
    }
}
