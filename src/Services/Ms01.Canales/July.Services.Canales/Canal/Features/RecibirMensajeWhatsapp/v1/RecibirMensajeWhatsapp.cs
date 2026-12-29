using System.Globalization;
using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Canales.Contracts;
using July.Services.Canales.Dtos.V1;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.Features.RecibirMensajeWhatsapp.V1;

/// <summary>El webhook sin interpretar. Devuelve cuántos mensajes nuevos se encolaron.</summary>
public sealed record RecibirMensajeWhatsappComando(ReadOnlyMemory<byte> Cuerpo, string? Firma) : ICommand<int>;

/// <summary>CU-08 flujo 1, pasos 2 a 5 y 4c, 5c.</summary>
public sealed partial class RecibirMensajeWhatsappManejador(
    IVerificadorFirmaWhatsapp verificador,
    IColaEntrada cola,
    ICanalWhatsapp canal,
    AvisoEspera aviso,
    CifradorColumna cifrador,
    TimeProvider reloj,
    IOptions<OpcionesCanales> opciones,
    ILogger<RecibirMensajeWhatsappManejador> registro
) : ICommandHandler<RecibirMensajeWhatsappComando, int>
{
    public const int LargoMaximoCuerpo = 256 * 1024;

    private const int LargoIdExterno = 128;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<int>> HandleAsync(RecibirMensajeWhatsappComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.Cuerpo.Length > LargoMaximoCuerpo)
        {
            return Error.Validacion("MS01.CUERPO_DEMASIADO_GRANDE", "La petición supera el tamaño admitido.");
        }

        if (!verificador.VerificarAutenticidad(comando.Cuerpo, comando.Firma))
        {
            Rechazado(registro, "FIRMA_INVALIDA", null);
            return Error.NoAutorizado("MS01.FIRMA_INVALIDA", "La firma del webhook no es válida.");
        }

        WebhookWhatsapp? webhook;
        try
        {
            webhook = JsonSerializer.Deserialize<WebhookWhatsapp>(comando.Cuerpo.Span, Json);
        }
        catch (JsonException)
        {
            webhook = null;
        }

        if (webhook is null)
        {
            return Error.Validacion("MS01.VALIDACION", "La petición no es válida.");
        }

        var mensajes =
            from entrada in webhook.Entry ?? []
            from cambio in entrada?.Changes ?? []
            from mensaje in cambio?.Value?.Messages ?? []
            where mensaje is not null
            select mensaje;

        var encolados = 0;
        foreach (var mensaje in mensajes)
        {
            encolados += await EncolarAsync(mensaje, cancelacion).ConfigureAwait(false) ? 1 : 0;
        }

        return encolados;
    }

    /// <summary><c>593 9XXXXXXXX</c> a <c>09XXXXXXXX</c>.</summary>
    private static string? Telefono(string? origen) =>
        origen is { Length: 12 } && origen.StartsWith("5939", StringComparison.Ordinal) && origen.All(char.IsAsciiDigit)
            ? "0" + origen[3..]
            : null;

    private static DateTimeOffset? Fecha(string? segundos) =>
        long.TryParse(segundos, NumberStyles.None, CultureInfo.InvariantCulture, out var s) && s < 4_102_444_800
            ? DateTimeOffset.FromUnixTimeSeconds(s)
            : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Mensaje de WhatsApp ignorado, de tipo {Tipo}.")]
    private static partial void Ignorado(ILogger registro, string tipo);

    /// <summary>
    /// Evento de seguridad (SCRUM-59). <paramref name="idExterno"/> es la huella: el original lleva el teléfono.
    /// </summary>
    [LoggerMessage(
        EventId = 5900,
        EventName = "WebhookRechazado",
        Level = LogLevel.Warning,
        Message = "Evento de seguridad: webhook de WhatsApp rechazado por {Motivo}, mensaje {IdExterno}."
    )]
    private static partial void Rechazado(ILogger registro, string motivo, string? idExterno);

    private async Task<bool> EncolarAsync(MensajeWhatsapp mensaje, CancellationToken cancelacion)
    {
        (TipoMensaje Tipo, string? Contenido, string? Opcion, string? Adjunto)? leido = mensaje.Type switch
        {
            "text" => (TipoMensaje.Texto, mensaje.Text?.Body, null, null),
            "image" when mensaje.Image?.Id is { } id => (
                TipoMensaje.Imagen,
                mensaje.Image.Caption ?? string.Empty,
                null,
                id
            ),
            "audio" when mensaje.Audio?.Id is { } id => (TipoMensaje.Audio, string.Empty, null, id),
            "interactive"
                when (mensaje.Interactive?.ButtonReply ?? mensaje.Interactive?.ListReply) is { Id: { } id } r => (
                TipoMensaje.Texto,
                r.Title,
                id,
                null
            ),
            _ => null,
        };
        var telefono = Telefono(mensaje.From);
        if (
            leido is not { Contenido: { } contenido } datos
            || telefono is null
            || mensaje.Id is not { Length: > 0 and <= LargoIdExterno } idExterno
        )
        {
            // Solo el tipo: el resto puede llevar datos personales.
            Ignorado(registro, mensaje.Type is { Length: <= 20 } tipo ? tipo : "desconocido");
            return false;
        }

        // El wamid lleva el teléfono en base64: sale de aquí solo su huella.
        var huella = Huella.De(idExterno);
        if (
            Fecha(mensaje.Timestamp) is not { } fecha
            || (reloj.GetUtcNow() - fecha).Duration() > opciones.Value.VentanaWebhook
        )
        {
            Rechazado(registro, "FUERA_DE_VENTANA", huella);
            return false;
        }

        var nuevo = await cola.EncolarAsync(
                new(
                    Guid.CreateVersion7(),
                    huella,
                    TipoCanal.Whatsapp,
                    Convert.ToBase64String(cifrador.Cifrar(telefono)),
                    null,
                    datos.Tipo,
                    contenido,
                    datos.Opcion is null ? [] : [datos.Opcion],
                    datos.Adjunto is null ? [] : [datos.Adjunto],
                    fecha,
                    Campanas.Etiqueta(mensaje.Referral?.SourceUrl, mensaje.Referral?.SourceId)
                ),
                cancelacion
            )
            .ConfigureAwait(false);
        if (nuevo)
        {
            await aviso
                .AvisarSiHayEsperaAsync(
                    Convert.ToHexStringLower(cifrador.Indice(telefono)),
                    m => canal.EnviarAsync(telefono, m, cancelacion),
                    cancelacion
                )
                .ConfigureAwait(false);
        }
        else
        {
            Rechazado(registro, "REPETIDO", huella);
        }

        return nuevo;
    }
}
