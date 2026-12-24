using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Dtos.V1;

/// <summary>Lo que MS-02 sabe para la ficha; la ficha completa es de MS-11.</summary>
public sealed record FichaDto(string? Linea, string? Necesidad, string? NumeroSeguimiento);

public sealed record MensajeDto(
    Guid IdMensaje,
    Emisor Emisor,
    TipoMensaje Tipo,
    string Contenido,
    IReadOnlyList<string> Opciones,
    IReadOnlyList<string> Adjuntos,
    DateTimeOffset FechaHora
)
{
    public static MensajeDto De(Mensaje m)
    {
        ArgumentNullException.ThrowIfNull(m);
        return new(
            m.IdMensaje,
            m.Emisor,
            m.Tipo,
            m.Contenido ?? string.Empty,
            [.. m.Opciones.OrderBy(o => o.Orden).Select(o => o.Texto)],
            [.. m.Adjuntos.OrderBy(a => a.Orden).Select(a => a.Url)],
            m.FechaHora
        );
    }
}

public sealed record ConversacionDto(
    Guid IdConversacion,
    TipoCanal Canal,
    EstadoConversacion Estado,
    string? CampanaCodigo,
    FichaDto Ficha,
    IReadOnlyList<MensajeDto> Historial
)
{
    public static ConversacionDto De(Conversacion c)
    {
        ArgumentNullException.ThrowIfNull(c);
        return new(
            c.IdConversacion,
            c.Canal,
            c.Estado,
            c.CampanaCodigo,
            new(c.LineaPropuesta, c.Necesidad, c.NumeroSeguimiento),
            [.. c.Historial.OrderBy(m => m.FechaHora).ThenBy(m => m.IdMensaje).Select(MensajeDto.De)]
        );
    }
}
