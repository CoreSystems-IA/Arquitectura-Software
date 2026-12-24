using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using July.BuildingBlocks.Core.Results;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.ValueObjects;

namespace July.Services.Simulaciones.Shared.Clients;

/// <summary>MS-08. El token de servicio de estas llamadas es de Seguridad (SCRUM-62): DelegatingHandler.</summary>
public sealed class CatalogoLineasHttp(HttpClient cliente) : ICatalogoLineas
{
    private static readonly Error NoDisponible = Error.NoDisponible(
        "MS07.CATALOGO_NO_DISPONIBLE",
        "El catálogo de líneas no respondió."
    );

    public Task<LineaVigente?> ObtenerAsync(string codigo, CancellationToken cancelacion) =>
        LeerAsync<LineaVigente>(Ruta(codigo), cancelacion);

    public Task<Condiciones?> CondicionesAsync(
        string codigo,
        decimal monto,
        int plazo,
        CancellationToken cancelacion
    ) =>
        LeerAsync<Condiciones>(
            string.Create(CultureInfo.InvariantCulture, $"{Ruta(codigo)}/condiciones?monto={monto}&plazo={plazo}"),
            cancelacion
        );

    private static string Ruta(string codigo) => $"v1/lineas-credito/{Uri.EscapeDataString(codigo)}";

    /// <summary><c>null</c> si es 404; cualquier otro fallo es «no disponible».</summary>
    private async Task<T?> LeerAsync<T>(string ruta, CancellationToken cancelacion)
        where T : class
    {
        try
        {
            using var respuesta = await cliente
                .GetAsync(new Uri(ruta, UriKind.Relative), cancelacion)
                .ConfigureAwait(false);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            respuesta.EnsureSuccessStatusCode();
            return await respuesta.Content.ReadFromJsonAsync<T>(cancelacion).ConfigureAwait(false)
                ?? throw new InvalidOperationException("La respuesta llegó vacía.");
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException(NoDisponible);
        }
    }
}
