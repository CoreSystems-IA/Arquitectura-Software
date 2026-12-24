using System.Net.Http.Json;
using July.Services.Comprension.Features.DetectarIntencion.V1;

namespace July.Services.Comprension.Shared.Clients;

/// <summary>Lectura de MS-08. El token de servicio de la llamada es de Seguridad (SCRUM-62).</summary>
public sealed class CatalogoLineasHttp(HttpClient cliente) : ICatalogoLineas
{
    public async Task<IReadOnlyList<LineaCatalogo>> VigentesAsync(CancellationToken cancelacion) =>
        await cliente
            .GetFromJsonAsync<List<LineaCatalogo>>(new Uri("v1/lineas-credito", UriKind.Relative), cancelacion)
            .ConfigureAwait(false)
        ?? throw new InvalidOperationException("MS-08 respondió sin líneas.");
}
