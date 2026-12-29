namespace July.Services.Auditoria.Models;

/// <summary>Lo que se anota de un evento, antes de encadenarlo.</summary>
public sealed record Anotacion(
    string Entidad,
    Guid IdEntidad,
    string Atributo,
    string? Valor,
    string Metodo,
    string? Paso,
    string? Capacidad,
    TipoAgente Agente,
    Guid? IdColaborador = null,
    Guid? IdMensajeOrigen = null
);
