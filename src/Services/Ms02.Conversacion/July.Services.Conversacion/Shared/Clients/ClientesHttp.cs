using System.Net.Http.Json;
using July.Services.Conversaciones.Contracts;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Shared.Clients;

/// <summary>MS-04. El token de servicio de estas llamadas es de Seguridad (SCRUM-62): DelegatingHandler.</summary>
public sealed class ProspectosHttp(HttpClient cliente) : IProspectos
{
    public async Task<ProspectoRespuesta> CrearAsync(
        Guid idProspecto,
        TipoCanal canal,
        string? telefono,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta("v1/prospectos"),
                new
                {
                    idProspecto,
                    canal,
                    telefono,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<ProspectoRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<ProspectoRespuesta> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/prospectos/{idProspecto}"), cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<ProspectoRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task RegistrarConsentimientoAsync(
        Guid idProspecto,
        bool aceptado,
        string versionAviso,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta($"v1/prospectos/{idProspecto}/consentimiento"),
                new { aceptado, versionAviso },
                cancelacion
            )
            .ConfigureAwait(false);
        respuesta.EnsureSuccessStatusCode();
    }

    public async Task ConsultarSocioAsync(Guid idProspecto, CancellationToken cancelacion)
    {
        // La condición queda en MS-04; MS-02 no la usa ni se la muestra al prospecto.
        using var respuesta = await cliente
            .PostAsync(Respuestas.Ruta($"v1/prospectos/{idProspecto}/consulta-socio"), null, cancelacion)
            .ConfigureAwait(false);
        respuesta.EnsureSuccessStatusCode();
    }
}

/// <summary>MS-05.</summary>
public sealed class LeadsHttp(HttpClient cliente) : ILeads
{
    public async Task<string> RegistrarAsync(
        Guid idProspecto,
        Guid idConversacion,
        string linea,
        string necesidad,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta("v1/leads"),
                new
                {
                    idProspecto,
                    idConversacion,
                    linea,
                    necesidad,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return (await respuesta.LeerAsync<Lead>(cancelacion).ConfigureAwait(false)).NumeroSeguimiento;
    }

    private sealed record Lead(string NumeroSeguimiento);
}

/// <summary>MS-03.</summary>
public sealed class ComprensionHttp(HttpClient cliente) : IComprension
{
    public async Task<IntencionRespuesta> DetectarAsync(
        Guid idConversacion,
        string texto,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(Respuestas.Ruta("v1/intenciones"), new { idConversacion, texto }, cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<IntencionRespuesta>(cancelacion).ConfigureAwait(false);
    }
}

/// <summary>Lectura de MS-08.</summary>
public sealed class CatalogoLineasHttp(HttpClient cliente) : ICatalogoLineas
{
    public async Task<IReadOnlyList<LineaOferta>> VigentesAsync(CancellationToken cancelacion) =>
        await cliente
            .GetFromJsonAsync<List<LineaOferta>>(Respuestas.Ruta("v1/lineas-credito"), cancelacion)
            .ConfigureAwait(false)
        ?? throw new InvalidOperationException("MS-08 respondió sin líneas.");
}

internal static class Respuestas
{
    public static async Task<T> LeerAsync<T>(this HttpResponseMessage respuesta, CancellationToken cancelacion)
    {
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(cancelacion).ConfigureAwait(false)
            ?? throw new InvalidOperationException("La respuesta llegó vacía.");
    }

    public static Uri Ruta(string ruta) => new(ruta, UriKind.Relative);
}
