using July.Services.Catalogo.Models;

namespace July.Services.Catalogo.Dtos.V1;

/// <summary><c>codigo</c>, <c>nombre</c> y <c>palabrasClave</c> los leen MS-02 y MS-03.</summary>
public sealed record LineaDto(
    string Codigo,
    string Nombre,
    IReadOnlyList<string> PalabrasClave,
    Guid IdLineaVersion,
    string Version,
    decimal Tasa,
    IReadOnlyList<int> Plazos,
    decimal MontoMinimo,
    decimal MontoMaximo,
    decimal SeguroTasaMensual,
    decimal CargosFijos,
    IReadOnlyList<string> Requisitos,
    IReadOnlyList<string> RequisitosAfiliacion
)
{
    public static LineaDto De(LineaCredito l)
    {
        ArgumentNullException.ThrowIfNull(l);
        return new(
            l.Codigo,
            l.Nombre,
            l.PalabrasClave,
            l.IdLineaVersion,
            l.Version,
            l.Tasa,
            l.Plazos,
            l.MontoMinimo,
            l.MontoMaximo,
            l.SeguroTasaMensual,
            l.CargosFijos,
            l.Requisitos,
            l.RequisitosAfiliacion
        );
    }
}

public sealed record CondicionesDto(string? Motivo, LineaDto Linea);
