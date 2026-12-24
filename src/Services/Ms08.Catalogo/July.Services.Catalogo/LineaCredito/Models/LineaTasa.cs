namespace July.Services.Catalogo.Models;

/// <summary>
/// Última tasa aprobada por línea (no está en DAT-02: puede llegar antes que la línea). Toda publicación la
/// escribe, y <see cref="Revision"/> impide que quede vigente una versión con la tasa anterior.
/// </summary>
public sealed class LineaTasa
{
    private LineaTasa() { }

    /// <summary>Código de línea normalizado.</summary>
    public string Clave { get; private set; } = string.Empty;

    public decimal Tasa { get; private set; }

    public Guid AprobadoPor { get; private set; }

    public DateTimeOffset OcurridoEn { get; private set; }

    public int Revision { get; private set; }

    /// <summary>Las claves de parámetro no admiten «_»: <c>tasaMicroAgro</c> es la de <c>MICRO_AGRO</c>.</summary>
    public static string Normalizar(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        return codigo.Replace("_", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
    }

    /// <summary>El parámetro de la base de conocimiento que da la tasa de un código.</summary>
    public static string Parametro(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        var partes = codigo.Split('_', StringSplitOptions.RemoveEmptyEntries);
        return "tasa" + string.Concat(partes.Select(p => p[..1] + p[1..].ToLowerInvariant()));
    }

    public static LineaTasa Registrar(string clave, decimal tasa, Guid aprobadoPor, DateTimeOffset ocurridoEn) =>
        new()
        {
            Clave = clave,
            Tasa = tasa,
            AprobadoPor = aprobadoPor,
            OcurridoEn = ocurridoEn,
        };

    /// <summary><c>false</c> si el evento es anterior al guardado: la tasa no retrocede.</summary>
    public bool Actualizar(decimal tasa, Guid aprobadoPor, DateTimeOffset ocurridoEn)
    {
        if (ocurridoEn < OcurridoEn)
        {
            return false;
        }

        Tasa = tasa;
        AprobadoPor = aprobadoPor;
        OcurridoEn = ocurridoEn;
        Revision++;
        return true;
    }

    /// <summary>Se publicó una versión con esta tasa.</summary>
    public void Usar() => Revision++;
}
