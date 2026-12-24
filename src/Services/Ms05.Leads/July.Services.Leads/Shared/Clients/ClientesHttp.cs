using System.Net;
using July.Services.Leads.Contracts;

namespace July.Services.Leads.Shared.Clients;

/// <summary>MS-08. El token de servicio de esta llamada es de Seguridad (SCRUM-62): DelegatingHandler.</summary>
public sealed class CatalogoLineasHttp(HttpClient cliente) : ICatalogoLineas
{
    public async Task<bool> VigenteAsync(string codigo, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(new Uri($"v1/lineas-credito/{Uri.EscapeDataString(codigo)}", UriKind.Relative), cancelacion)
            .ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        respuesta.EnsureSuccessStatusCode();
        return true;
    }
}
