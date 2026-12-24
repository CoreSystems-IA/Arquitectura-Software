using July.Services.Shared.Enumeraciones;

namespace July.Services.Precalificaciones.Dtos.V1;

public sealed record PrecalificacionDto(
    ResultadoPrecalificacion Resultado,
    decimal CapacidadPago,
    bool ResultadoCondicionado,
    IReadOnlyList<string> Factores,
    string Explicacion,
    string VersionReglas,
    string? NumeroCasoRevision
);
