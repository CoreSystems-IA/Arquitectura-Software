using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.Dtos.V1;

public sealed record SolicitudDto(
    Guid IdSolicitud,
    Guid IdLead,
    Guid IdProspecto,
    string Linea,
    decimal? Monto,
    int? Plazo,
    string? Destino,
    decimal? IngresosMensuales,
    OrigenDato? IngresosOrigen,
    string? ActividadEconomica,
    OrigenDato? ActividadOrigen,
    EstadoSolicitud Estado,
    DateTimeOffset CreadaEn,
    Guid? IdSimulacionElegida,
    DateTimeOffset? SimulacionElegidaEn,
    ResultadoPrecalificacion? Resultado,
    decimal? CapacidadPago,
    bool ResultadoCondicionado,
    IReadOnlyList<string> Factores,
    string? VersionReglas,
    DateTimeOffset? PrecalificadoEn,
    string? NumeroCasoRevision
)
{
    public static SolicitudDto De(SolicitudCredito s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(
            s.IdSolicitud,
            s.IdLead,
            s.IdProspecto,
            s.LineaCodigo,
            s.Monto,
            s.Plazo,
            s.Destino,
            s.IngresosMensuales,
            s.IngresosOrigen,
            s.ActividadEconomica,
            s.ActividadOrigen,
            s.Estado,
            s.CreadaEn,
            s.IdSimulacionElegida,
            s.SimulacionElegidaEn,
            s.Resultado,
            s.CapacidadPago,
            s.ResultadoCondicionado,
            s.Factores,
            s.VersionReglas,
            s.PrecalificadoEn,
            s.NumeroCasoRevision
        );
    }
}

/// <summary>Lo que ven el asesor y el Comité al avanzar la solicitud: sin datos del prospecto.</summary>
public sealed record ResolucionDto(
    Guid IdSolicitud,
    Guid IdLead,
    EstadoSolicitud Estado,
    IReadOnlyList<string> Documentos
)
{
    public static ResolucionDto De(SolicitudCredito s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(s.IdSolicitud, s.IdLead, s.Estado, s.Documentos);
    }
}

public sealed record CampoPendienteDto(CampoSolicitud? CampoPendiente);

public sealed record ErrorCampo(CampoSolicitud Campo, string Motivo);

public sealed record RegistroDto(IReadOnlyList<ErrorCampo> Errores, CampoSolicitud? CampoPendiente);

public sealed record ResumenDto(string Resumen);

public sealed record CambioLineaDto(SolicitudDto Solicitud, string? Motivo);
