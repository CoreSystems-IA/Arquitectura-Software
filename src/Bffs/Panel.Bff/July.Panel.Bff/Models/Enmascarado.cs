using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace July.Panel.Bff.Models;

/// <summary>
/// Enmascarado por campo (SCRUM-93): quien no es el asesor asignado ve <c>******1234</c>, <c>a***@dominio</c> y los
/// nombres con iniciales. Se aplica por nombre de campo, a cualquier profundidad.
/// </summary>
public static partial class Enmascarado
{
    private const string MotivoCierre = "motivoCierre";

    // Texto que alguien escribió a mano: puede traer una cédula, un teléfono o un correo.
    private static readonly HashSet<string> TextoLibre = new(StringComparer.Ordinal)
    {
        "necesidad",
        "destino",
        "actividadEconomica",
        "actividadRegistrada",
        "contenido",
        "opciones",
        "documentos",
        "valorAnterior",
        "valorNuevo",
        MotivoCierre,
    };

    /// <summary>Enmascara en el sitio y devuelve el mismo nodo.</summary>
    /// <param name="nodo">Respuesta de un servicio.</param>
    /// <param name="veMotivoCierre">El motivo de cierre es texto libre: solo para el jefe y el asesor asignado.</param>
    public static JsonNode? Aplicar(JsonNode? nodo, bool veMotivoCierre = false)
    {
        if (nodo is JsonArray lista)
        {
            foreach (var elemento in lista)
            {
                Aplicar(elemento, veMotivoCierre);
            }
        }
        else if (nodo is JsonObject objeto)
        {
            foreach (var (campo, valor) in objeto.ToList())
            {
                if (campo == MotivoCierre && !veMotivoCierre)
                {
                    objeto.Remove(campo);
                }
                else if (valor is JsonValue v && v.TryGetValue<string>(out var texto))
                {
                    objeto[campo] = campo switch
                    {
                        "cedula" or "telefono" => Numero(texto),
                        "correo" => Correo(texto),
                        "nombres" => Nombres(texto),
                        _ when TextoLibre.Contains(campo) => Texto(texto),
                        _ => texto,
                    };
                }
                else if (valor is JsonArray textos && TextoLibre.Contains(campo))
                {
                    for (var i = 0; i < textos.Count; i++)
                    {
                        if (textos[i] is JsonValue t && t.TryGetValue<string>(out var uno))
                        {
                            textos[i] = Texto(uno);
                        }
                    }
                }
                else
                {
                    Aplicar(valor, veMotivoCierre);
                }
            }
        }

        return nodo;
    }

    public static string Numero(string valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        return "******" + (valor.Length > 4 ? valor[^4..] : string.Empty);
    }

    public static string Correo(string valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        var arroba = valor.IndexOf('@', StringComparison.Ordinal);
        return arroba < 1 ? "***" : $"{valor[0]}***{valor[arroba..]}";
    }

    /// <summary>La primera palabra entera y del resto solo la inicial: no se sabe cuál es apellido.</summary>
    public static string Nombres(string valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        var partes = valor.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', partes.Select((p, i) => i == 0 && partes.Length > 1 ? p : $"{p[0]}."));
    }

    /// <summary>Correos y números de 9 dígitos o más dentro de un texto.</summary>
    public static string Texto(string valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        var sinCorreos = CorreoEnTexto().Replace(valor, "$1***@$2");
        return NumeroEnTexto().Replace(sinCorreos, m => Numero(string.Concat(m.Value.Where(char.IsAsciiDigit))));
    }

    [GeneratedRegex(@"([^\s@<>()\[\],;:""])[^\s@<>()\[\],;:""]*@([^\s@<>()\[\],;:""]+\.\p{L}{2,})")]
    private static partial Regex CorreoEnTexto();

    // Los lookarounds dejan en paz los identificadores (GUID).
    [GeneratedRegex(@"(?<![\w-])\+?[0-9](?:[ -]?[0-9]){8,}(?![\w-])")]
    private static partial Regex NumeroEnTexto();
}
