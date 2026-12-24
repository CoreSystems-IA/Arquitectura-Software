using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace Tests.Shared.Api;

public static class ProblemaHttp
{
    /// <summary>La respuesta cumple el esquema <c>Problema</c> de <c>comun/errores.yaml</c>.</summary>
    public static async Task DebeSerProblemaAsync(
        this HttpResponseMessage respuesta,
        HttpStatusCode estado,
        string codigo,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(respuesta);
        respuesta.StatusCode.Should().Be(estado);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(cancelacion).ConfigureAwait(false);
        problema.GetProperty("codigo").GetString().Should().Be(codigo);
        problema.GetProperty("status").GetInt32().Should().Be((int)estado);
        problema.TryGetProperty("type", out _).Should().BeTrue();
        problema.TryGetProperty("title", out _).Should().BeTrue();
    }
}
