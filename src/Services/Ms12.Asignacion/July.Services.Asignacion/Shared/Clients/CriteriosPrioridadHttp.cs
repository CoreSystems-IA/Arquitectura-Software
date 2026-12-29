using System.Globalization;
using System.Net.Http.Json;
using July.Services.Asignacion.Contracts;

namespace July.Services.Asignacion.Shared.Clients;

/// <summary>MS-11. El token de servicio de estas llamadas es de Seguridad (SCRUM-62): DelegatingHandler.</summary>
public sealed class CriteriosPrioridadHttp(HttpClient cliente) : ICriteriosPrioridad
{
    public async Task<int?> MaxReactivacionesAsync(CancellationToken cancelacion)
    {
        try
        {
            var regla = await cliente
                .GetFromJsonAsync<Regla>(new Uri("v1/reglas-prioridad/vigente", UriKind.Relative), cancelacion)
                .ConfigureAwait(false);
            var texto = regla?.Parametros?.GetValueOrDefault("maxReactivaciones");
            return int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var maximo) ? maximo : null;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Cualquier fallo (404, red, plazo, circuito abierto) es «se reintenta»: sin criterios no se cuenta.
            return null;
        }
    }

    private sealed record Regla(IReadOnlyDictionary<string, string>? Parametros);
}
