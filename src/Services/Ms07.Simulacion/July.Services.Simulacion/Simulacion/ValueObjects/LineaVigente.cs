namespace July.Services.Simulaciones.ValueObjects;

/// <summary>Lo que el cálculo usa de la versión vigente de la línea (MS-08).</summary>
public sealed record LineaVigente(
    string Codigo,
    Guid IdLineaVersion,
    string Version,
    decimal Tasa,
    IReadOnlyList<int> Plazos,
    decimal MontoMinimo,
    decimal MontoMaximo,
    decimal SeguroTasaMensual,
    decimal CargosFijos
);

/// <summary>Una fila de la tabla de amortización.</summary>
public sealed record Cuota(int Numero, decimal Valor, decimal Capital, decimal Interes, decimal Saldo);
