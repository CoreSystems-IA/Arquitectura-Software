namespace July.Services.Comprension.Features.DetectarIntencion.V1;

/// <summary>Línea de crédito vigente del catálogo, con lo que MS-03 necesita para reconocerla.</summary>
public sealed record LineaCatalogo(string Codigo, string Nombre, IReadOnlyList<string>? PalabrasClave);

/// <summary>Puerto hacia MS-08 (src/Contracts/openapi/ms08-catalogo).</summary>
public interface ICatalogoLineas
{
    Task<IReadOnlyList<LineaCatalogo>> VigentesAsync(CancellationToken cancelacion);
}
