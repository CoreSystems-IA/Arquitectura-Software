using July.Services.Entrega.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Entrega.Dtos.V1;

/// <summary>La ficha completa, con la identidad. El historial lo une el BFF con <c>IdConversacion</c>.</summary>
public sealed record FichaDto(
    Guid IdLead,
    string? NumeroSeguimiento,
    Guid IdProspecto,
    Guid IdConversacion,
    string? Linea,
    string? Necesidad,
    Prioridad? Prioridad,
    Guid? IdReglaPrioridad,
    string? Nombres,
    string? Cedula,
    string? Telefono,
    string? Correo,
    CondicionSocio? CondicionSocio,
    int? Edad,
    string? ActividadRegistrada,
    decimal? Monto,
    int? Plazo,
    string? Destino,
    decimal? IngresosMensuales,
    OrigenDato? IngresosOrigen,
    string? ActividadEconomica,
    OrigenDato? ActividadOrigen,
    ResultadoPrecalificacion? Resultado,
    decimal? CapacidadPago,
    bool? ResultadoCondicionado,
    IReadOnlyList<string> Factores,
    string? NumeroCasoRevision,
    string? VersionReglas,
    string? VersionLinea,
    decimal? Tasa,
    decimal? CuotaMensual,
    decimal? TotalPagar,
    Guid? IdCita,
    string? Agencia,
    DateTimeOffset? FechaCita,
    IReadOnlyList<string> DatosFaltantes,
    Guid? IdAsesor,
    DateTimeOffset GeneradaEn
)
{
    public static FichaDto De(FichaLead f)
    {
        ArgumentNullException.ThrowIfNull(f);
        return new(
            f.IdLead,
            f.NumeroSeguimiento,
            f.IdProspecto,
            f.IdConversacion,
            f.Linea,
            f.Necesidad,
            f.Prioridad,
            f.IdReglaPrioridad,
            f.Nombres,
            f.Cedula,
            f.Telefono,
            f.Correo,
            f.CondicionSocio,
            f.Edad,
            f.ActividadRegistrada,
            f.Monto,
            f.Plazo,
            f.Destino,
            f.IngresosMensuales,
            f.IngresosOrigen,
            f.ActividadEconomica,
            f.ActividadOrigen,
            f.Resultado,
            f.CapacidadPago,
            f.ResultadoCondicionado,
            f.Factores,
            f.NumeroCasoRevision,
            f.VersionReglas,
            f.VersionLinea,
            f.Tasa,
            f.CuotaMensual,
            f.TotalPagar,
            f.IdCita,
            f.Agencia,
            f.FechaCita,
            f.DatosFaltantes,
            f.IdAsesor,
            f.GeneradaEn!.Value
        );
    }
}
