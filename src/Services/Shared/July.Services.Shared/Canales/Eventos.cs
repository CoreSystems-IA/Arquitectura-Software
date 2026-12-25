using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Canales;

// Mensajes de MS-01 (src/Contracts/asyncapi/ms01-canales). El teléfono viaja siempre cifrado (base64).

/// <summary>Su <c>Id</c> es <c>IdMensaje</c>: republicarlo no duplica.</summary>
public sealed record MensajeRecibido(
    Guid IdMensaje,
    string IdExterno,
    TipoCanal Canal,
    string? TelefonoCifrado,
    string? HuellaSesion,
    TipoMensaje Tipo,
    string Contenido,
    IReadOnlyList<string> Opciones,
    IReadOnlyList<string> Adjuntos,
    DateTimeOffset FechaHora,
    string? CampanaEtiqueta,
    string? CampanaCodigo
) : IntegrationEvent
{
    public const string Clave = "ms01.mensaje-recibido";

    /// <summary>En <c>Contenido</c>, lo que va entre estas marcas es un dato personal cifrado (base64).</summary>
    public const char InicioCifrado = '\u0002';

    public const char FinCifrado = '\u0003';

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>Comando de MS-02 hacia MS-01.</summary>
public sealed record EnviarMensaje(
    Guid IdMensaje,
    Guid IdConversacion,
    TipoCanal Canal,
    string? TelefonoCifrado,
    string? HuellaSesion,
    TipoMensaje Tipo,
    string Contenido,
    IReadOnlyList<string> Opciones,
    IReadOnlyList<string> Adjuntos
) : IntegrationEvent
{
    public const string Clave = "ms01.enviar-mensaje";

    public override string ClaveEnrutamiento => Clave;
}

public sealed record MensajeEntregado(Guid IdMensaje, Guid IdConversacion, TipoCanal Canal, DateTimeOffset FechaHora)
    : IntegrationEvent
{
    public const string Clave = "ms01.mensaje-entregado";

    public override string ClaveEnrutamiento => Clave;
}
