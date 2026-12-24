namespace July.Services.Canales.Models;

/// <summary>Catálogo de campañas de marketing (tabla <c>campana</c> de DAT-02).</summary>
public sealed class Campana
{
    public const int LargoCodigo = 60;
    public const int LargoNombre = 150;

    public required string Codigo { get; init; }

    public required string Nombre { get; init; }

    public DateOnly? Inicio { get; init; }

    public DateOnly? Fin { get; init; }

    public bool Vigente { get; init; } = true;

    public required Guid PublicadoPor { get; init; }

    public bool EstaVigente(DateOnly fecha) =>
        Vigente && (Inicio is null || fecha >= Inicio) && (Fin is null || fecha <= Fin);
}
