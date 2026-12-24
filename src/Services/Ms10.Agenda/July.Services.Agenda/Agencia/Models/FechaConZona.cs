using System.Globalization;
using System.Text.RegularExpressions;

namespace July.Services.Agenda.Models;

/// <summary>Las fechas del contrato llevan zona.</summary>
public static partial class FechaConZona
{
    /// <summary>ISO 8601 con zona (<c>Z</c> o <c>±hh:mm</c>), en UTC. Sin zona se tomaría la del servidor.</summary>
    public static bool Leer(string? texto, out DateTimeOffset utc)
    {
        utc = default;
        if (
            texto is null
            || !Forma().IsMatch(texto)
            || !DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
        )
        {
            return false;
        }

        utc = fecha.ToUniversalTime();
        return true;
    }

    [GeneratedRegex(@"^\d{4}-\d\d-\d\dT\d\d:\d\d(:\d\d(\.\d{1,7})?)?(Z|[+-]\d\d:\d\d)\z")]
    private static partial Regex Forma();
}
