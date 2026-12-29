namespace July.Services.Auditoria.Models;

/// <summary>De qué cuelga una entidad (hijo → padre): con esto se reconstruye el recorrido de un lead.</summary>
public sealed record Vinculo(string Entidad, Guid IdEntidad, string EntidadPadre, Guid IdPadre);
