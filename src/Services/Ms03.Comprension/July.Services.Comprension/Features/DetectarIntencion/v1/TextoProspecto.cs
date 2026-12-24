using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace July.Services.Comprension.Features.DetectarIntencion.V1;

/// <summary>Lo que el código hace con el texto: quitar datos personales y comprobar lo que dice el modelo.</summary>
public static partial class TextoProspecto
{
    /// <summary>Sustituye correos, teléfonos ecuatorianos y cédulas o RUC por marcadores.</summary>
    public static string Anonimizar(string texto)
    {
        var sinCorreos = Correo().Replace(texto, "[CORREO]");
        var sinTelefonos = Telefono().Replace(sinCorreos, "[TELEFONO]");
        return Identificacion().Replace(sinTelefonos, "[CEDULA]");
    }

    /// <summary>Minúsculas, sin tildes y con un solo espacio.</summary>
    public static string Normalizar(string texto)
    {
        var letras = texto
            .Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return Espacios().Replace(string.Concat(letras), " ").ToLowerInvariant();
    }

    /// <summary>El código, el nombre o una palabra clave de la línea aparece como palabra completa.</summary>
    public static bool Menciona(string texto, LineaCatalogo linea)
    {
        var normalizado = Normalizar(texto);
        return new[] { linea.Codigo, linea.Nombre }
            .Concat(linea.PalabrasClave ?? [])
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Any(t =>
                Regex.IsMatch(
                    normalizado,
                    $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(Normalizar(t.Trim()))}(?![\p{{L}}\p{{N}}])"
                )
            );
    }

    public static bool ContieneMonto(string texto, decimal monto) =>
        Cantidades(texto).Any(c => c.Unidad is "" or "mil" && c.Valor * (c.Unidad == "mil" ? 1000 : 1) == monto);

    /// <summary>En meses: «24», «24 meses» o «2 años».</summary>
    public static bool ContienePlazo(string texto, int meses) =>
        Cantidades(texto).Any(c => c.Unidad != "mil" && c.Valor * (c.Unidad.StartsWith('a') ? 12 : 1) == meses);

    // shortcut: solo cifras (con «mil»); ni «cinco mil», «un año», «15 000» ni «2 años y 6 meses».
    private static IEnumerable<(decimal Valor, string Unidad)> Cantidades(string texto)
    {
        foreach (Match m in Cantidad().Matches(Normalizar(texto)))
        {
            var cifra = m.Groups["n"].Value;
            // El último separador es decimal si le siguen una o dos cifras; los demás son de miles.
            var corte = cifra.LastIndexOfAny(['.', ',']);
            var decimales = corte >= 0 && cifra.Length - corte <= 3 ? cifra[(corte + 1)..] : string.Empty;
            var enteros = cifra[..(cifra.Length - (decimales.Length == 0 ? 0 : decimales.Length + 1))]
                .Replace(".", string.Empty, StringComparison.Ordinal)
                .Replace(",", string.Empty, StringComparison.Ordinal);
            if (
                enteros.Length <= 15
                && decimal.TryParse($"{enteros}.{decimales}", CultureInfo.InvariantCulture, out var valor)
            )
            {
                yield return (valor, m.Groups["u"].Value);
            }
        }
    }

    [GeneratedRegex(@"[\p{L}\p{N}._%+-]+@[\p{L}\p{N}.-]+\.\p{L}{2,}")]
    private static partial Regex Correo();

    // Móvil (09…) o fijo (02… a 07…), con 0 o +593 y espacios, puntos o guiones. No empieza dentro de un monto.
    [GeneratedRegex(
        @"(?<!\d)(?<!\d[.,])(?:\(?\+?593\)?[\s.-]*\(?0?|\(?0)(?:9\)?(?:[\s.-]*\d){8}|[2-7]\)?(?:[\s.-]*\d){7})(?!\d)"
    )]
    private static partial Regex Telefono();

    // Seguidos, o 10 o 13 cifras separadas por un espacio o un guion («110 345 678 9»); punto y coma no separan,
    // así que «15.000 a 24 meses» queda igual.
    // shortcut: dos montos pegados que sumen 10 cifras («10000 20000») también se ocultan; afinar si molesta.
    [GeneratedRegex(
        @"(?<!\d)(?:\d{13}|\d{10})(?!\d)|(?<!\d)(?<!\d[.,])\d(?:[ -]?\d){9}(?:(?:[ -]?\d){3})?(?!\d|[.,]\d)"
    )]
    private static partial Regex Identificacion();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();

    // «ano» es «año» ya sin la tilde.
    [GeneratedRegex(@"(?<![0-9])(?<n>[0-9]+(?:[.,][0-9]+)*)(?:\s*(?<u>mil|mes(?:es)?|anos?)\b)?")]
    private static partial Regex Cantidad();
}
