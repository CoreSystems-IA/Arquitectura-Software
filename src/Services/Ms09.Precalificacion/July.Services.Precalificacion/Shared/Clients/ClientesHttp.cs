using System.Net;
using System.Net.Http.Json;
using July.BuildingBlocks.Core.Results;
using July.Services.Precalificaciones.Contracts;

namespace July.Services.Precalificaciones.Shared.Clients;

/// <summary>MS-06. El token de servicio de estas llamadas es de Seguridad (SCRUM-62): DelegatingHandler.</summary>
public sealed class SolicitudesHttp(HttpClient cliente) : ISolicitudes
{
    private static readonly Error NoDisponible = Error.NoDisponible(
        "MS09.SOLICITUDES_NO_DISPONIBLE",
        "El servicio de solicitudes no respondió."
    );

    public Task<SolicitudLeida?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        cliente.LeerAsync<SolicitudLeida>($"v1/solicitudes/{idSolicitud}", NoDisponible, cancelacion);
}

/// <summary>MS-07.</summary>
public sealed class SimulacionesHttp(HttpClient cliente) : ISimulaciones
{
    private static readonly Error NoDisponible = Error.NoDisponible(
        "MS09.SIMULACIONES_NO_DISPONIBLE",
        "El servicio de simulaciones no respondió."
    );

    public Task<SimulacionLeida?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion) =>
        cliente.LeerAsync<SimulacionLeida>($"v1/simulaciones/{idSimulacion}", NoDisponible, cancelacion);
}

/// <summary>MS-04.</summary>
public sealed class ProspectosHttp(HttpClient cliente) : IProspectos
{
    private static readonly Error NoDisponible = Error.NoDisponible(
        "MS09.PROSPECTOS_NO_DISPONIBLE",
        "El servicio de prospectos no respondió."
    );

    public Task<ProspectoLeido?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion) =>
        cliente.LeerAsync<ProspectoLeido>($"v1/prospectos/{idProspecto}", NoDisponible, cancelacion);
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
