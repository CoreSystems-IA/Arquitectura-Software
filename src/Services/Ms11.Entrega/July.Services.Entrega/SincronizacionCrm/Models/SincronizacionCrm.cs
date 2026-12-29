using July.Services.Shared.Enumeraciones;

namespace July.Services.Entrega.Models;

public enum EstadoSincronizacion
{
    [ValorCls("PENDIENTE")]
    Pendiente,

    [ValorCls("SINCRONIZADO")]
    Sincronizado,

    [ValorCls("FALLIDO")]
    Fallido,

    [ValorCls("CANCELADO")]
    Cancelado,
}

/// <summary>
/// Bandeja de salida al CRM, una fila por lead. No guarda qué se envía: sale de la ficha al enviar.
/// </summary>
public sealed class SincronizacionCrm
{
    private SincronizacionCrm() { }

    public Guid IdLead { get; private set; }

    /// <summary>Sube con cada cambio de la fila: entre dos réplicas solo una la reclama.</summary>
    public int Revision { get; private set; }

    /// <summary>Sube con cada cambio de lo que guarda el CRM: lo que cambie en vuelo se envía después.</summary>
    public int Version { get; private set; }

    public EstadoSincronizacion Estado { get; private set; }

    /// <summary>HMAC de lo que guarda el CRM: dice si hay algo nuevo sin guardar los datos otra vez.</summary>
    public byte[]? Huella { get; private set; }

    /// <summary><c>idCRM</c> de DAT-02: único.</summary>
    public string? IdCrm { get; private set; }

    /// <summary>El registro del CRM que ya es de otro lead del mismo prospecto.</summary>
    public string? IdCrmCompartido { get; private set; }

    public int Intentos { get; private set; }

    public DateTimeOffset? ProximoIntento { get; private set; }

    /// <summary>Mientras no venza, otra réplica no la envía.</summary>
    public DateTimeOffset? EnVueloHasta { get; private set; }

    public DateTimeOffset? SincronizadoEn { get; private set; }

    public DateTimeOffset ActualizadoEn { get; private set; }

    /// <summary>Cuándo se le confirmó el cierre al asesor (paso 55): una sola vez.</summary>
    public DateTimeOffset? CierreAvisadoEn { get; private set; }

    public static SincronizacionCrm Nueva(Guid idLead) => new() { IdLead = idLead };

    public bool Toca(DateTimeOffset ahora) =>
        Estado == EstadoSincronizacion.Pendiente && ProximoIntento <= ahora && !(EnVueloHasta > ahora);

    /// <summary>Queda pendiente si lo que guarda el CRM cambió.</summary>
    public void Anotar(byte[] huella, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(huella);
        if (Estado != EstadoSincronizacion.Cancelado && Huella is not null && huella.AsSpan().SequenceEqual(Huella))
        {
            return;
        }

        Huella = huella;
        Version++;
        Pendiente(ahora);
    }

    /// <summary><c>false</c> si ya se había avisado.</summary>
    public bool AvisarCierre(DateTimeOffset ahora)
    {
        if (CierreAvisadoEn is not null)
        {
            return false;
        }

        CierreAvisadoEn = ahora;
        Cambiar(ahora);
        return true;
    }

    public void Reclamar(DateTimeOffset hasta)
    {
        EnVueloHasta = hasta;
        Revision++;
    }

    /// <summary>Retiró el consentimiento: no se envía más. Lo que ya está en el CRM se queda.</summary>
    public void Cancelar(DateTimeOffset ahora)
    {
        (Estado, ProximoIntento, EnVueloHasta) = (EstadoSincronizacion.Cancelado, null, null);
        Cambiar(ahora);
    }

    /// <summary>El CRM aceptó. <c>false</c> si se canceló mientras tanto.</summary>
    public bool Enviada(string idCrm, bool esDeOtroLead, int version, DateTimeOffset ahora)
    {
        (IdCrm, IdCrmCompartido) = esDeOtroLead ? (null, idCrm) : (idCrm, (string?)null);
        (SincronizadoEn, EnVueloHasta, Intentos) = (ahora, null, 0);
        var vigente = Estado != EstadoSincronizacion.Cancelado;
        if (vigente)
        {
            var alDia = Version == version;
            Estado = alDia ? EstadoSincronizacion.Sincronizado : EstadoSincronizacion.Pendiente;
            ProximoIntento = alDia ? null : ahora;
        }

        Cambiar(ahora);
        return vigente;
    }

    /// <summary>El CRM falló. <c>true</c> si con este se agotaron los intentos.</summary>
    public bool Fallar(int maximo, TimeSpan esperaInicial, DateTimeOffset ahora)
    {
        EnVueloHasta = null;
        Cambiar(ahora);
        if (Estado != EstadoSincronizacion.Pendiente)
        {
            return false;
        }

        Intentos++;
        if (Intentos < maximo)
        {
            ProximoIntento = ahora + (esperaInicial * Math.Pow(2, Math.Min(Intentos - 1, 20)));
            return false;
        }

        (Estado, ProximoIntento) = (EstadoSincronizacion.Fallido, null);
        return true;
    }

    /// <summary>No se llegó a llamar al CRM: no cuenta como intento.</summary>
    public void Posponer(DateTimeOffset hasta, DateTimeOffset ahora)
    {
        (ProximoIntento, EnVueloHasta) = (hasta, null);
        Cambiar(ahora);
    }

    /// <summary>Lo pide el jefe comercial. <c>false</c> si está cancelada.</summary>
    public bool Reintentar(DateTimeOffset ahora)
    {
        if (Estado is EstadoSincronizacion.Cancelado)
        {
            return false;
        }

        if (Estado is not EstadoSincronizacion.Sincronizado)
        {
            Pendiente(ahora);
        }

        return true;
    }

    private void Pendiente(DateTimeOffset ahora)
    {
        // EnVueloHasta se respeta: un envío en curso no se duplica.
        (Estado, Intentos, ProximoIntento) = (EstadoSincronizacion.Pendiente, 0, ahora);
        Cambiar(ahora);
    }

    private void Cambiar(DateTimeOffset ahora)
    {
        ActualizadoEn = ahora;
        Revision++;
    }
}
