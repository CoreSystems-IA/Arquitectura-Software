using System.Globalization;
using System.Text.RegularExpressions;

namespace July.Services.Solicitudes.ValueObjects;

/// <summary>Lee lo que el prospecto escribe. Ante la duda no adivina: se vuelve a preguntar.</summary>
public static partial class LecturaValores
{
    private const decimal Maximo = 999_999_999_999.99m; // NUMBER(14,2)
    private const int LargoMaximo = 60;

    /// <summary>«5000», «$5.000», «5,000.50», «1.400,50», «5000 dólares», «5 mil»; <c>null</c> si no se entiende.</summary>
    public static decimal? Dinero(string? texto)
    {
        if (texto is null || texto.Length > LargoMaximo || FormaDinero().Match(texto.Trim()) is not { Success: true } m)
        {
            return null;
        }

        // Un separador seguido de tres dígitos es de miles; si no, decimal.
        if (FormaNumero().Match(m.Groups["num"].Value) is not { Success: true } n)
        {
            return null;
        }

        var entero = n.Groups["ent"].Value.Replace(".", string.Empty, StringComparison.Ordinal);
        entero = entero.Replace(",", string.Empty, StringComparison.Ordinal);
        if (
            !decimal.TryParse(
                $"{entero}.{n.Groups["dec"].Value}",
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var valor
            )
        )
        {
            return null;
        }

        var factor = m.Groups["mil"].Success ? 1000 : 1;
        return valor > 0 && valor <= Maximo / factor ? valor * factor : null;
    }

    /// <summary>Meses de «24», «24 meses» o «2 años»; <c>null</c> si no se entiende.</summary>
    public static int? Plazo(string? texto)
    {
        if (texto is null || texto.Length > LargoMaximo || FormaPlazo().Match(texto.Trim()) is not { Success: true } m)
        {
            return null;
        }

        var meses = int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
        meses *= m.Groups["anios"].Success ? 12 : 1;
        return meses is > 0 and <= short.MaxValue ? meses : null;
    }

    [GeneratedRegex(
        @"^(?:(?:usd|\$)\s*)?(?<num>[0-9]+(?:[.,][0-9]+)*)(?:\s*(?<mil>mil))?(?:\s*(?:d[oó]lares|usd|\$))?\s*\.?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex FormaDinero();

    [GeneratedRegex(
        @"^(?:(?<ent>[1-9][0-9]{0,2}(?<s>[.,])[0-9]{3}(?:\k<s>[0-9]{3})*)|(?<ent>[0-9]+))(?:(?(s)(?!\k<s>))[.,](?<dec>[0-9]{1,2}))?$"
    )]
    private static partial Regex FormaNumero();

    [GeneratedRegex(
        @"^(?<n>[0-9]{1,5})\s*(?:(?<anios>años?|anos?)|mes(?:es)?)?\s*\.?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex FormaPlazo();
}
