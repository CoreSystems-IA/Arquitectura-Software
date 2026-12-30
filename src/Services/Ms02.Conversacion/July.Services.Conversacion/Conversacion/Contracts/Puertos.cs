using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Contracts;

public interface IConversacionRepositorio
{
    Task<Conversacion?> ObtenerAsync(Guid idConversacion, CancellationToken cancelacion);

    /// <summary>Con el historial en orden cronológico.</summary>
    Task<Conversacion?> ObtenerConHistorialAsync(Guid idConversacion, CancellationToken cancelacion);

    /// <summary>La que no está CERRADA; hay a lo más una por prospecto y canal.</summary>
    Task<Conversacion?> BuscarAbiertaAsync(Guid idProspecto, TipoCanal canal, CancellationToken cancelacion);

    /// <summary>Las suyas sin cerrar y las que esperan asesor, lo más reciente primero; sin historial.</summary>
    Task<IReadOnlyList<Conversacion>> DeAsesorAsync(Guid idAsesor, int maximo, CancellationToken cancelacion);

    Task<bool> ExisteMensajeAsync(string idExterno, CancellationToken cancelacion);

    Task<Mensaje?> ObtenerMensajeAsync(Guid idMensaje, CancellationToken cancelacion);

    /// <summary>Las opciones del último mensaje de texto de July; las plantillas no cuentan.</summary>
    Task<IReadOnlyList<string>> OpcionesOfrecidasAsync(Guid idConversacion, CancellationToken cancelacion);

    /// <summary>Las vencidas, de la más antigua a la más reciente.</summary>
    Task<IReadOnlyList<Guid>> VencidasAsync(
        DateTimeOffset limite,
        int omitir,
        int cuantas,
        CancellationToken cancelacion
    );

    void Agregar(Conversacion conversacion);

    /// <summary>La más reciente a la que se le mostró el aviso, en cualquier estado.</summary>
    Task<Conversacion?> UltimaConAvisoAsync(Guid idProspecto, TipoCanal canal, CancellationToken cancelacion);

    Task<RetiroPendiente?> BuscarRetiroAsync(string clave, CancellationToken cancelacion);

    /// <summary>Los retiros pendientes, del más antiguo al más reciente.</summary>
    Task<IReadOnlyList<RetiroPendiente>> RetirosAsync(int omitir, int cuantos, CancellationToken cancelacion);

    void Agregar(RetiroPendiente retiro);

    void Quitar(RetiroPendiente retiro);

    /// <summary><c>false</c> si otra petición cambió la conversación; no queda nada pendiente.</summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

public sealed record ProspectoRespuesta(
    Guid IdProspecto,
    string? Telefono,
    string? Nombres = null,
    string? Cedula = null,
    string? Correo = null,
    CondicionSocio? CondicionSocio = null,
    bool? ConsentimientoAceptado = null
);

/// <summary>Un «no» de negocio de otro servicio: su código y su texto, sin datos personales.</summary>
public sealed record Rechazo(string Codigo, string Texto);

/// <summary>El valor o el rechazo; un fallo técnico no llega aquí, se propaga.</summary>
public sealed record Contestacion<T>(T? Valor, Rechazo? Rechazo = null)
    where T : class;

/// <summary>MS-04. Un fallo se propaga: quien llama decide si reintenta.</summary>
public interface IProspectos
{
    Task<ProspectoRespuesta> CrearAsync(
        Guid idProspecto,
        TipoCanal canal,
        string? telefono,
        CancellationToken cancelacion
    );

    Task<ProspectoRespuesta> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion);

    Task RegistrarConsentimientoAsync(
        Guid idProspecto,
        bool aceptado,
        string versionAviso,
        CancellationToken cancelacion
    );

    Task ConsultarSocioAsync(Guid idProspecto, CancellationToken cancelacion);

    /// <summary>Un solo dato (NOMBRES, CEDULA, CORREO o TELEFONO); <c>null</c> si quedó guardado.</summary>
    Task<Rechazo?> RegistrarIdentidadAsync(
        Guid idProspecto,
        CampoSolicitud campo,
        string valor,
        CancellationToken cancelacion
    );
}

public sealed record LeadRespuesta(Guid IdLead, string NumeroSeguimiento);

public sealed record LeadLeido(Guid IdConversacion, string Linea, EstadoLead? Estado = null);

/// <summary>MS-05.</summary>
public interface ILeads
{
    /// <summary>Idempotente por conversación.</summary>
    Task<LeadRespuesta> RegistrarAsync(
        Guid idProspecto,
        Guid idConversacion,
        string linea,
        string necesidad,
        CancellationToken cancelacion
    );

    Task<LeadLeido> ObtenerAsync(Guid idLead, CancellationToken cancelacion);

    Task IniciarCapturaAsync(Guid idLead, CancellationToken cancelacion);

    Task<Rechazo?> ElegirLineaAsync(Guid idLead, string linea, CancellationToken cancelacion);
}

public sealed record SolicitudRespuesta(
    EstadoSolicitud Estado,
    Guid IdLead = default,
    string Linea = "",
    decimal? Monto = null,
    int? Plazo = null,
    Guid? IdSimulacionElegida = null
);

/// <summary><c>Motivo</c>: lo que de la solicitud confirmada no cabe en la línea nueva.</summary>
public sealed record CambioLineaRespuesta(string? Motivo);

public sealed record DatoSolicitud(CampoSolicitud Campo, string Valor);

public sealed record ErrorDato(CampoSolicitud Campo, string Motivo);

public sealed record RegistroRespuesta(IReadOnlyList<ErrorDato> Errores, CampoSolicitud? CampoPendiente);

/// <summary>MS-06.</summary>
public interface ISolicitudes
{
    /// <summary>Una por lead: repetir devuelve la que ya tiene.</summary>
    Task<Contestacion<SolicitudRespuesta>> IniciarAsync(
        Guid idSolicitud,
        Guid idLead,
        Guid idProspecto,
        string linea,
        CancellationToken cancelacion
    );

    Task<CampoSolicitud?> CampoPendienteAsync(Guid idSolicitud, CancellationToken cancelacion);

    Task<RegistroRespuesta> RegistrarAsync(
        Guid idSolicitud,
        IReadOnlyList<DatoSolicitud> datos,
        CancellationToken cancelacion
    );

    Task<string> ResumenAsync(Guid idSolicitud, CancellationToken cancelacion);

    Task ConfirmarAsync(Guid idSolicitud, CancellationToken cancelacion);

    /// <summary><c>null</c> si aún no existe.</summary>
    Task<SolicitudRespuesta?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion);

    Task<Contestacion<CambioLineaRespuesta>> CambiarLineaAsync(
        Guid idSolicitud,
        string linea,
        CancellationToken cancelacion
    );

    Task ElegirAsync(Guid idSolicitud, Guid idSimulacion, CancellationToken cancelacion);
}

public sealed record SimulacionRespuesta(
    Guid IdSimulacion,
    string Linea,
    string Origen,
    decimal Monto,
    int Plazo,
    decimal Tasa,
    decimal CuotaMensual,
    decimal Intereses,
    decimal Seguros,
    decimal Cargos,
    decimal TotalPagar
);

public sealed record CuotaRespuesta(int Numero, decimal Cuota, decimal Capital, decimal Interes, decimal Saldo);

/// <summary>MS-07.</summary>
public interface ISimulaciones
{
    /// <summary>Por fecha.</summary>
    Task<IReadOnlyList<SimulacionRespuesta>> ListarAsync(Guid idSolicitud, CancellationToken cancelacion);

    Task<Contestacion<SimulacionRespuesta>> CalcularAsync(
        Guid idSimulacion,
        Guid idSolicitud,
        string linea,
        decimal monto,
        int plazo,
        CancellationToken cancelacion
    );

    Task<IReadOnlyList<CuotaRespuesta>> TablaAsync(Guid idSimulacion, CancellationToken cancelacion);

    /// <summary><c>null</c> si ninguna cabe o la línea dejó de estar vigente.</summary>
    Task<SimulacionRespuesta?> AlternativaAsync(
        Guid idBase,
        Guid idSimulacion,
        decimal capacidadPago,
        CancellationToken cancelacion
    );
}

public sealed record PrecalificacionRespuesta(
    ResultadoPrecalificacion Resultado,
    decimal CapacidadPago,
    string Explicacion,
    string? NumeroCasoRevision = null
);

/// <summary>MS-09.</summary>
public interface IPrecalificaciones
{
    Task<Contestacion<PrecalificacionRespuesta>> PrecalificarAsync(Guid idSolicitud, CancellationToken cancelacion);
}

public sealed record AgenciaRespuesta(string Codigo, string Nombre);

public sealed record CitaRespuesta(string Agencia, DateTimeOffset FechaHora);

/// <summary>MS-10.</summary>
public interface IAgenda
{
    /// <summary>Las activas.</summary>
    Task<IReadOnlyList<AgenciaRespuesta>> AgenciasAsync(CancellationToken cancelacion);

    /// <summary>Los libres más cercanos; <c>null</c> si la agencia ya no está activa.</summary>
    Task<IReadOnlyList<DateTimeOffset>?> HorariosAsync(
        string agencia,
        DateTimeOffset desde,
        CancellationToken cancelacion
    );

    /// <summary>El 404 (agencia inactiva) también es un rechazo.</summary>
    Task<Contestacion<CitaRespuesta>> ReservarAsync(
        Guid idCita,
        Guid idLead,
        string agencia,
        DateTimeOffset fechaHora,
        CancellationToken cancelacion
    );

    Task<Contestacion<CitaRespuesta>> ConfirmarAsync(Guid idCita, CancellationToken cancelacion);

    Task<Contestacion<CitaRespuesta>> ReprogramarAsync(
        Guid idCita,
        DateTimeOffset fechaHora,
        CancellationToken cancelacion
    );

    /// <summary>Por fecha.</summary>
    Task<IReadOnlyList<CitaRespuesta>> CitasAsync(Guid idLead, CancellationToken cancelacion);
}

public sealed record IntencionRespuesta(
    Intencion Intencion,
    string? LineaCodigo,
    decimal? Monto = null,
    int? Plazo = null,
    string? Destino = null
);

/// <summary>MS-03.</summary>
public interface IComprension
{
    Task<IntencionRespuesta> DetectarAsync(Guid idConversacion, string texto, CancellationToken cancelacion);
}

public sealed record LineaOferta(string Codigo, string Nombre, decimal Tasa = 0);

public sealed record LineaCondiciones(
    decimal MontoMinimo,
    decimal MontoMaximo,
    IReadOnlyList<int> Plazos,
    decimal Tasa = 0,
    string Nombre = ""
);

/// <summary>MS-08.</summary>
public interface ICatalogoLineas
{
    /// <summary>La versión vigente de una línea.</summary>
    Task<LineaCondiciones> ObtenerAsync(string codigo, CancellationToken cancelacion);

    Task<IReadOnlyList<LineaOferta>> VigentesAsync(CancellationToken cancelacion);

    /// <summary><c>null</c> si la línea ya no está vigente.</summary>
    Task<IReadOnlyList<string>?> RequisitosAsync(
        string codigo,
        CondicionSocio condicion,
        CancellationToken cancelacion
    );
}
