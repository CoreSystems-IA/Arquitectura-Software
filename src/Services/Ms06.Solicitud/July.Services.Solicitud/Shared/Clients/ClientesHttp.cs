using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using July.BuildingBlocks.Core.Results;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.Shared.Clients;

/// <summary>MS-04. El token de servicio de estas llamadas es de Seguridad (SCRUM-62): DelegatingHandler.</summary>
public sealed class ProspectosHttp(HttpClient cliente) : IProspectos
{
    private static readonly Error NoDisponible = Error.NoDisponible(
        "MS06.PROSPECTOS_NO_DISPONIBLE",
        "El servicio de prospectos no respondió."
    );

    public async Task<IdentidadProspecto> IdentidadAsync(Guid idProspecto, CancellationToken cancelacion) =>
        await cliente
            .LeerAsync<IdentidadProspecto>($"v1/prospectos/{idProspecto}", NoDisponible, cancelacion)
            .ConfigureAwait(false)
        ?? IdentidadProspecto.Ninguna;
}

/// <summary>MS-08.</summary>
public sealed class CatalogoLineasHttp(HttpClient cliente) : ICatalogoLineas
{
    private static readonly Error NoDisponible = Error.NoDisponible(
        "MS06.CATALOGO_NO_DISPONIBLE",
        "El catálogo de líneas no respondió."
    );

    public Task<LineaVigente?> ObtenerAsync(string codigo, CancellationToken cancelacion) =>
        cliente.LeerAsync<LineaVigente>(Ruta(codigo), NoDisponible, cancelacion);

    public Task<Condiciones?> CondicionesAsync(
        string codigo,
        decimal monto,
        int? plazo,
        CancellationToken cancelacion
    ) =>
        cliente.LeerAsync<Condiciones>(
            string.Create(CultureInfo.InvariantCulture, $"{Ruta(codigo)}/condiciones?monto={monto}")
                + (plazo is null ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"&plazo={plazo}")),
            NoDisponible,
            cancelacion
        );

    private static string Ruta(string codigo) => $"v1/lineas-credito/{Uri.EscapeDataString(codigo)}";
}

/// <summary>MS-07.</summary>
public sealed class SimulacionesHttp(HttpClient cliente) : ISimulaciones
{
    private static readonly Error NoDisponible = Error.NoDisponible(
        "MS06.SIMULACIONES_NO_DISPONIBLE",
        "El servicio de simulaciones no respondió."
    );

    public Task<SimulacionLeida?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion) =>
        cliente.LeerAsync<SimulacionLeida>($"v1/simulaciones/{idSimulacion}", NoDisponible, cancelacion);
}

internal static class Lecturas
{
    /// <summary><c>null</c> si es 404; cualquier otro fallo es «no disponible».</summary>
    public static async Task<T?> LeerAsync<T>(
        this HttpClient cliente,
        string ruta,
        Error noDisponible,
        CancellationToken cancelacion
    )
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
            // Sin la excepción original: podría traer datos personales.
            throw new DependenciaNoDisponibleException(noDisponible);
        }
    }
}
