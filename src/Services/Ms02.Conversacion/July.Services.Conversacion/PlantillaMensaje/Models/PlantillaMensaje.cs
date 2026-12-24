using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Models;

/// <summary>CLS-01 <c>PlantillaMensaje</c> (guiones, menús y preguntas frecuentes).</summary>
public sealed partial class PlantillaMensaje
{
    public const int LargoClave = 120;
    public const int LargoVersion = 20;
    public const int LargoTexto = 4000;
    public const int LargoOpcion = 120;
    public const int LargoProveedor = 120;

    private PlantillaMensaje() { }

    public Guid IdPlantilla { get; private set; }

    public TipoPlantilla Tipo { get; private set; }

    /// <summary>Solo en PREGUNTA_FRECUENTE.</summary>
    public string? Clave { get; private set; }

    public string Version { get; private set; } = string.Empty;

    public bool Vigente { get; private set; }

    public Guid PublicadoPor { get; private set; }

    public DateTimeOffset PublicadoEn { get; private set; }

    public string Texto { get; private set; } = string.Empty;

    public string? PlantillaProveedor { get; private set; }

    public List<OpcionPlantilla> Opciones { get; private set; } = [];

    public static bool ExigeProveedor(TipoPlantilla tipo) =>
        tipo is TipoPlantilla.Retoma or TipoPlantilla.Recordatorio or TipoPlantilla.Reactivacion;

    public static PlantillaMensaje Publicar(
        TipoPlantilla tipo,
        string? clave,
        string version,
        string texto,
        IEnumerable<string> opciones,
        string? plantillaProveedor,
        Guid publicadoPor,
        DateTimeOffset ahora
    ) =>
        new()
        {
            IdPlantilla = Guid.CreateVersion7(),
            Tipo = tipo,
            Clave = string.IsNullOrEmpty(clave) ? null : clave,
            Version = version,
            Vigente = true,
            PublicadoPor = publicadoPor,
            PublicadoEn = ahora,
            Texto = texto,
            PlantillaProveedor = plantillaProveedor,
            Opciones = opciones.Select((o, i) => new OpcionPlantilla(i + 1, o)).ToList(),
        };

    /// <summary>
    /// La pregunta frecuente cuya clave tiene todas sus palabras en el texto; con varias, la de clave más larga.
    /// </summary>
    public static PlantillaMensaje? BuscarRespuesta(IEnumerable<PlantillaMensaje> frecuentes, string texto)
    {
        var palabras = Palabras(texto).ToHashSet();
        return frecuentes
            .Select(p => (Plantilla: p, Clave: Palabras(p.Clave ?? string.Empty).ToList()))
            .Where(p => p.Clave.Count > 0 && p.Clave.TrueForAll(palabras.Contains))
            .OrderByDescending(p => p.Clave.Count)
            .Select(p => p.Plantilla)
            .FirstOrDefault();
    }

    /// <summary>Palabras en minúsculas, sin tildes ni signos.</summary>
    public static IEnumerable<string> Palabras(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var limpio = texto
            .Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        return string.Concat(limpio).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Los nombres que el texto pide entre llaves.</summary>
    public static IReadOnlyList<string> VariablesDe(string texto) =>
        [.. Variable().Matches(texto).Select(m => m.Groups[1].Value)];

    /// <summary>El texto con cada <c>{nombre}</c> sustituido.</summary>
    public string Componer(IReadOnlyDictionary<string, string> datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        return datos.Aggregate(Texto, (texto, d) => texto.Replace($"{{{d.Key}}}", d.Value, StringComparison.Ordinal));
    }

    [GeneratedRegex(@"\{([^{}]+)\}")]
    private static partial Regex Variable();
}

public sealed record OpcionPlantilla(int Orden, string Texto);
