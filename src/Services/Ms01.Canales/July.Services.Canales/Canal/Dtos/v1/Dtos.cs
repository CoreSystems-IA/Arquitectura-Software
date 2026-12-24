using System.Text.Json.Serialization;

namespace July.Services.Canales.Dtos.V1;

public sealed record SesionDto(string TokenSesion);

public sealed record CuerpoMensajeWeb(string? IdExterno, string? Contenido);

// Formato del webhook de Meta Cloud API; solo lo que se lee.
public sealed record WebhookWhatsapp(IReadOnlyList<EntradaWebhook?>? Entry);

public sealed record EntradaWebhook(IReadOnlyList<CambioWebhook?>? Changes);

public sealed record CambioWebhook(ValorWebhook? Value);

public sealed record ValorWebhook(IReadOnlyList<MensajeWhatsapp?>? Messages);

public sealed record MensajeWhatsapp(
    string? Id,
    string? From,
    string? Timestamp,
    string? Type,
    TextoWhatsapp? Text,
    MedioWhatsapp? Image,
    MedioWhatsapp? Audio,
    InteractivoWhatsapp? Interactive,
    ReferidoWhatsapp? Referral
);

public sealed record TextoWhatsapp(string? Body);

public sealed record MedioWhatsapp(string? Id, string? Caption);

public sealed record InteractivoWhatsapp(
    [property: JsonPropertyName("button_reply")] RespuestaWhatsapp? ButtonReply,
    [property: JsonPropertyName("list_reply")] RespuestaWhatsapp? ListReply
);

public sealed record RespuestaWhatsapp(string? Id, string? Title);

public sealed record ReferidoWhatsapp(
    [property: JsonPropertyName("source_url")] string? SourceUrl,
    [property: JsonPropertyName("source_id")] string? SourceId
);
