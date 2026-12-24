using July.Services.Simulaciones.Models;

namespace July.Services.Simulaciones.Dtos.V1;

public sealed record SimulacionDto(
    Guid IdSimulacion,
    Guid IdSolicitud,
    Guid IdLineaVersion,
    string Linea,
    string VersionLinea,
    OrigenSimulacion Origen,
    decimal Monto,
    int Plazo,
    decimal Tasa,
    decimal CuotaMensual,
    decimal Intereses,
    decimal Seguros,
    decimal Cargos,
    decimal TotalPagar,
    DateTimeOffset CalculadaEn
)
{
    public static SimulacionDto De(Simulacion s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(
            s.IdSimulacion,
            s.IdSolicitud,
            s.IdLineaVersion,
            s.LineaCodigo,
            s.LineaVersion,
            s.Origen,
            s.Monto,
            s.Plazo,
            s.Tasa,
            s.CuotaMensual,
            s.Intereses,
            s.Seguros,
            s.Cargos,
            s.TotalPagar,
            s.CalculadaEn
        );
    }
}

public sealed record CuotaDto(int Numero, decimal Cuota, decimal Capital, decimal Interes, decimal Saldo);

/// <summary><c>simulacion</c> es nula si ninguna alternativa cabe.</summary>
public sealed record AlternativaDto(SimulacionDto? Simulacion);
