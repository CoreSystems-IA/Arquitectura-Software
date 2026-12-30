using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Models;

/// <summary>
/// El retiro del consentimiento que MS-04 aún no registró (R2): uno por persona y canal, hasta que lo registre.
/// </summary>
public sealed class RetiroPendiente
{
    private RetiroPendiente() { }

    /// <summary>Web: la huella de la sesión. WhatsApp: el índice ciego del teléfono. 64 hex.</summary>
    public string Clave { get; private set; } = string.Empty;

    public TipoCanal Canal { get; private set; }

    /// <summary>Como llegó en el evento; <c>null</c> en la web, donde basta la clave.</summary>
    public string? TelefonoCifrado { get; private set; }

    public DateTimeOffset RecibidoEn { get; private set; }

    public static RetiroPendiente Anotar(
        string clave,
        TipoCanal canal,
        string? telefonoCifrado,
        DateTimeOffset recibidoEn
    ) =>
        new()
        {
            Clave = clave,
            Canal = canal,
            TelefonoCifrado = telefonoCifrado,
            RecibidoEn = recibidoEn,
        };
}
