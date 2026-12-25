using System.Text.RegularExpressions;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Shared.Canales;

namespace July.Services.Canales.Features;

/// <summary>
/// Cédulas, teléfonos y correos que escribe el prospecto salen cifrados desde que entran: ni Redis, ni el outbox,
/// ni el broker los ven. MS-02 los descifra con las mismas llaves.
/// </summary>
internal static partial class DatosPersonales
{
    public static string Proteger(string texto, CifradorColumna cifrador)
    {
        // Las marcas que traiga el texto se quitan: nadie puede fabricar un cifrado.
        var limpio = texto
            .Replace($"{MensajeRecibido.InicioCifrado}", string.Empty, StringComparison.Ordinal)
            .Replace($"{MensajeRecibido.FinCifrado}", string.Empty, StringComparison.Ordinal);
        return Dato()
            .Replace(limpio, m =>
                $"{MensajeRecibido.InicioCifrado}{Convert.ToBase64String(cifrador.Cifrar(m.Value))}{MensajeRecibido.FinCifrado}"
            );
    }

    // Correo, o 10 dígitos o más (como los enmascara MS-02).
    [GeneratedRegex(@"[^\s@<>()\[\],;:""]+@[^\s@<>()\[\],;:""]+\.\p{L}{2,}|[0-9](?:[ -]*[0-9]){9,}")]
    private static partial Regex Dato();
}
