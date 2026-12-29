using System.Text.Json;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;

namespace July.Services.Entrega.Models;

/// <summary>Lo que MS-04 sabe del prospecto.</summary>
public sealed record DatosProspecto(
    string? Nombres,
    string? Cedula,
    string? Telefono,
    string? Correo,
    CondicionSocio CondicionSocio,
    int? Edad,
    string? ActividadRegistrada
);

/// <summary>De la solicitud de MS-06.</summary>
public sealed record DatosSolicitud(
    decimal? Monto,
    int? Plazo,
    string? Destino,
    decimal? IngresosMensuales,
    OrigenDato? IngresosOrigen,
    string? ActividadEconomica,
    OrigenDato? ActividadOrigen
);

/// <summary>De la simulación elegida en MS-07.</summary>
public sealed record DatosSimulacion(string VersionLinea, decimal Tasa, decimal CuotaMensual, decimal TotalPagar);

/// <summary>
/// Proyección <c>FICHA_LEAD</c> (CLS-01 <c>Lead.generarFicha</c> y <c>priorizar</c>; vista <c>v_ficha_lead</c> de
/// DAT-02). Los eventos la marcan pendiente y un trabajo la arma leyendo a los demás. El historial no está:
/// es de MS-02 y lo une el BFF por <see cref="IdConversacion"/>.
/// </summary>
public sealed class FichaLead
{
    private static readonly TimeSpan PrimeraEspera = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromHours(1);

    private FichaLead() { }

    public Guid IdLead { get; private set; }

    /// <summary>Sube con cada cambio: lo que se leyó antes de un evento nuevo no se guarda encima.</summary>
    public int Revision { get; private set; }

    /// <summary>El lead fue APTO o A_REVISAR alguna vez: se entrega y se mantiene al día.</summary>
    public bool Entregar { get; private set; }

    /// <summary><c>null</c>: no hay nada por armar.</summary>
    public DateTimeOffset? ProximoIntento { get; private set; }

    public int Intentos { get; private set; }

    public DateTimeOffset? GeneradaEn { get; private set; }

    public Guid IdProspecto { get; private set; }

    public Guid IdConversacion { get; private set; }

    public string? Linea { get; private set; }

    /// <summary>El de MS-05 cuando se armó la ficha.</summary>
    public EstadoLead? EstadoLead { get; private set; }

    public string? NumeroSeguimiento { get; private set; }

    public string? Necesidad { get; private set; }

    public ResultadoPrecalificacion? Resultado { get; private set; }

    public DateTimeOffset? PrecalificadoEn { get; private set; }

    public Guid? IdSolicitud { get; private set; }

    public Guid? IdSimulacion { get; private set; }

    public decimal? CapacidadPago { get; private set; }

    public bool? ResultadoCondicionado { get; private set; }

    public string? FactoresJson { get; private set; }

    public IReadOnlyList<string> Factores =>
        FactoresJson is null ? [] : JsonSerializer.Deserialize<List<string>>(FactoresJson)!;

    public string? NumeroCasoRevision { get; private set; }

    public string? VersionReglas { get; private set; }

    public string? Nombres { get; private set; }

    public string? Cedula { get; private set; }

    public string? Telefono { get; private set; }

    public string? Correo { get; private set; }

    public CondicionSocio? CondicionSocio { get; private set; }

    public int? Edad { get; private set; }

    public string? ActividadRegistrada { get; private set; }

    public decimal? Monto { get; private set; }

    public int? Plazo { get; private set; }

    public string? Destino { get; private set; }

    public decimal? IngresosMensuales { get; private set; }

    public OrigenDato? IngresosOrigen { get; private set; }

    public string? ActividadEconomica { get; private set; }

    public OrigenDato? ActividadOrigen { get; private set; }

    public string? VersionLinea { get; private set; }

    public decimal? Tasa { get; private set; }

    public decimal? CuotaMensual { get; private set; }

    public decimal? TotalPagar { get; private set; }

    public Guid? IdCita { get; private set; }

    public string? Agencia { get; private set; }

    public DateTimeOffset? FechaCita { get; private set; }

    public DateTimeOffset? CitaRegistradaEn { get; private set; }

    /// <summary>MS-12 agotó los intentos de reactivación (A6).</summary>
    public DateTimeOffset? ReactivacionesAgotadasEn { get; private set; }

    /// <summary>La última vez que el prospecto confirmó su cita.</summary>
    public DateTimeOffset? CitaConfirmadaEn { get; private set; }

    public Prioridad? Prioridad { get; private set; }

    public Guid? IdReglaPrioridad { get; private set; }

    /// <summary>Cuándo se cerró el lead (paso 51). El estado final y el motivo se leen de MS-05.</summary>
    public DateTimeOffset? CerradoEn { get; private set; }

    public string? MotivoCierre { get; private set; }

    public Guid? IdAsesor { get; private set; }

    public DateTimeOffset? FechaAsignacion { get; private set; }

    /// <summary>Lo que falta para completar la ficha (PC-14).</summary>
    public IReadOnlyList<string> DatosFaltantes =>
        [
            .. new (string Dato, bool Falta)[]
            {
                ("nombres", Nombres is null),
                ("cedula", Cedula is null),
                ("telefono", Telefono is null),
                ("correo", Correo is null),
                ("simulacion", CuotaMensual is null),
            }
                .Where(d => d.Falta)
                .Select(d => d.Dato),
        ];

    public static FichaLead Nueva(Guid idLead) => new() { IdLead = idLead };

    /// <summary>
    /// Un aviso viejo o repetido no pisa al nuevo, pero un APTO atrasado sigue entregando el lead.
    /// <c>false</c> si nada cambió.
    /// </summary>
    public bool Precalificar(LeadPrecalificado evento, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(evento);
        var entrega = !Entregar && evento.Resultado != ResultadoPrecalificacion.NoApto;
        Entregar |= entrega;
        var nuevo = !(evento.OcurridoEn <= PrecalificadoEn);
        if (nuevo)
        {
            IdProspecto = evento.IdProspecto;
            IdConversacion = evento.IdConversacion;
            Linea = evento.Linea;
            Resultado = evento.Resultado;
            PrecalificadoEn = evento.OcurridoEn;
            IdSolicitud = evento.IdSolicitud ?? IdSolicitud;
            IdSimulacion = evento.IdSimulacion;
            CapacidadPago = evento.CapacidadPago;
            ResultadoCondicionado = evento.ResultadoCondicionado;
            FactoresJson = evento.Factores is null ? null : JsonSerializer.Serialize(evento.Factores);
            NumeroCasoRevision = evento.NumeroCasoRevision;
            VersionReglas = evento.VersionReglas;
        }

        return Cambio(nuevo || entrega, ahora);
    }

    public bool RegistrarCita(
        Guid idCita,
        string agencia,
        DateTimeOffset fechaHora,
        DateTimeOffset en,
        DateTimeOffset ahora
    )
    {
        if (en <= CitaRegistradaEn)
        {
            return false;
        }

        (IdCita, Agencia, FechaCita, CitaRegistradaEn) = (idCita, agencia, fechaHora, en);
        return Cambio(true, ahora);
    }

    public bool AgotarReactivaciones(DateTimeOffset en, DateTimeOffset ahora)
    {
        if (en <= ReactivacionesAgotadasEn)
        {
            return false;
        }

        ReactivacionesAgotadasEn = en;
        return Cambio(true, ahora);
    }

    public bool ConfirmarCita(DateTimeOffset en, DateTimeOffset ahora)
    {
        if (en <= CitaConfirmadaEn)
        {
            return false;
        }

        CitaConfirmadaEn = en;
        return Cambio(true, ahora);
    }

    /// <summary>No rehace la ficha: solo dice quién puede leerla.</summary>
    public bool RegistrarAsesor(Guid idAsesor, DateTimeOffset fechaAsignacion)
    {
        if (CerradoEn is not null || fechaAsignacion <= FechaAsignacion)
        {
            return false;
        }

        (IdAsesor, FechaAsignacion) = (idAsesor, fechaAsignacion);
        Revision++;
        return true;
    }

    /// <summary>Paso 53: hay que rehacer la ficha y llevar el estado final al CRM. Quien cierra es el asesor.</summary>
    public bool Cerrar(Guid idAsesor, DateTimeOffset en, DateTimeOffset ahora)
    {
        if (CerradoEn is not null)
        {
            return false;
        }

        (CerradoEn, IdAsesor) = (en, idAsesor);
        return Cambio(true, ahora);
    }

    public bool Pendiente(DateTimeOffset ahora) => ProximoIntento <= ahora;

    /// <summary>Guarda lo leído y deja de estar pendiente. <c>generarFicha()</c>.</summary>
    public void Generar(
        string numeroSeguimiento,
        string necesidad,
        EstadoLead estado,
        DatosProspecto prospecto,
        DatosSolicitud? solicitud,
        DatosSimulacion? simulacion,
        DateTimeOffset ahora,
        string? motivoCierre = null
    )
    {
        ArgumentNullException.ThrowIfNull(prospecto);
        (NumeroSeguimiento, Necesidad, EstadoLead) = (numeroSeguimiento, necesidad, estado);
        MotivoCierre = motivoCierre;
        (Nombres, Cedula, Telefono, Correo) = (
            prospecto.Nombres,
            prospecto.Cedula,
            prospecto.Telefono,
            prospecto.Correo
        );
        (CondicionSocio, Edad, ActividadRegistrada) = (
            prospecto.CondicionSocio,
            prospecto.Edad,
            prospecto.ActividadRegistrada
        );
        (Monto, Plazo, Destino) = (solicitud?.Monto, solicitud?.Plazo, solicitud?.Destino);
        (IngresosMensuales, IngresosOrigen) = (solicitud?.IngresosMensuales, solicitud?.IngresosOrigen);
        (ActividadEconomica, ActividadOrigen) = (solicitud?.ActividadEconomica, solicitud?.ActividadOrigen);
        (VersionLinea, Tasa, CuotaMensual, TotalPagar) = (
            simulacion?.VersionLinea,
            simulacion?.Tasa,
            simulacion?.CuotaMensual,
            simulacion?.TotalPagar
        );
        GeneradaEn = ahora;
        Terminar();
    }

    /// <summary><c>priorizar(criterios)</c>. Sin criterios no hay prioridad. <c>true</c> si cambió.</summary>
    public bool Priorizar(ReglaNegocio? criterios)
    {
        if (criterios is null || Resultado is not { } resultado)
        {
            return false;
        }

        // Sin reactivaciones queda FRIO; solo una confirmación posterior del prospecto lo recupera (A6).
        var frio = ReactivacionesAgotadasEn is { } agotadas && !(CitaConfirmadaEn > agotadas);
        var prioridad = frio
            ? July.Services.Shared.Enumeraciones.Prioridad.Frio
            : criterios.Calcular(resultado, IdCita is not null);
        if (prioridad == Prioridad && criterios.IdRegla == IdReglaPrioridad)
        {
            return false;
        }

        (Prioridad, IdReglaPrioridad) = (prioridad, criterios.IdRegla);
        return true;
    }

    /// <summary>
    /// Retiró el consentimiento (R1, R2): no se arma la ficha ni se conservan sus datos personales.
    /// </summary>
    public void Descartar()
    {
        (Nombres, Cedula, Telefono, Correo, Necesidad) = (null, null, null, null, null);
        MotivoCierre = null;
        (CondicionSocio, Edad, ActividadRegistrada) = (null, null, null);
        (Monto, Plazo, Destino, ActividadEconomica, ActividadOrigen) = (null, null, null, null, null);
        (IngresosMensuales, IngresosOrigen, CapacidadPago, FactoresJson) = (null, null, null, null);
        (CuotaMensual, TotalPagar) = (null, null);
        GeneradaEn = null;
        Terminar();
    }

    /// <summary>Hay que volver a mirar al prospecto en MS-04 (retiró el consentimiento).</summary>
    public void Revisar(DateTimeOffset ahora)
    {
        (ProximoIntento, Intentos) = (ahora, 0);
        Revision++;
    }

    /// <summary>No hay nada que armar: el lead no se entrega.</summary>
    public void SinEntrega() => Terminar();

    /// <summary>Un servicio no respondió: espera cada vez el doble, hasta una hora. No se abandona.</summary>
    public void Reintentar(DateTimeOffset ahora)
    {
        var espera = PrimeraEspera * Math.Pow(2, Math.Min(Intentos, 10));
        ProximoIntento = ahora + (espera < EsperaMaxima ? espera : EsperaMaxima);
        Intentos++;
        Revision++;
    }

    private void Terminar()
    {
        (ProximoIntento, Intentos) = (null, 0);
        Revision++;
    }

    private bool Cambio(bool hubo, DateTimeOffset ahora)
    {
        if (!hubo)
        {
            return false;
        }

        // Sin entrega también se revisa el consentimiento: la precalificación trae datos personales.
        if (Entregar || IdProspecto != Guid.Empty)
        {
            (ProximoIntento, Intentos) = (ahora, 0);
        }

        Revision++;
        return true;
    }
}
