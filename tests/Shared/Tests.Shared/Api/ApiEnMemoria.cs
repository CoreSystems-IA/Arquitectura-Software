using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Tests.Shared.Seguridad;

namespace Tests.Shared.Api;

/// <summary>La API de un servicio en el mismo proceso, en Kestrel sobre un puerto libre de 127.0.0.1.</summary>
public sealed class ApiEnMemoria : IAsyncDisposable
{
    private ApiEnMemoria(WebApplication app)
    {
        App = app;
        Cliente = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
    }

    public WebApplication App { get; }

    public HttpClient Cliente { get; }

    public static async Task<ApiEnMemoria> IniciarAsync(
        string audiencia,
        Action<WebApplicationBuilder> registrar,
        Action<WebApplication> mapear
    )
    {
        ArgumentNullException.ThrowIfNull(registrar);
        ArgumentNullException.ThrowIfNull(mapear);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder
            .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = TokensPrueba.Validacion(audiencia);
            });
        builder.Services.AddAuthorization();
        registrar(builder);

        var app = builder.Build();
        mapear(app);
        await app.StartAsync().ConfigureAwait(false);
        return new ApiEnMemoria(app);
    }

    /// <summary>Usa este token en las siguientes peticiones; <c>null</c> para no enviar ninguno.</summary>
    public void Autenticar(string? token) =>
        Cliente.DefaultRequestHeaders.Authorization = token is null
            ? null
            : new AuthenticationHeaderValue("Bearer", token);

    public async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo,
        string ruta,
        object? cuerpo,
        CancellationToken cancelacion
    )
    {
        using var peticion = new HttpRequestMessage(metodo, ruta)
        {
            Content = cuerpo is null ? null : JsonContent.Create(cuerpo),
        };
        return await Cliente.SendAsync(peticion, cancelacion).ConfigureAwait(false);
    }

    /// <summary>«MÉTODO ruta» de cada endpoint <c>/v1</c> mapeado, para compararlo con el contrato.</summary>
    public IReadOnlyList<string> Operaciones() =>
        [
            .. ((IEndpointRouteBuilder)App)
                .DataSources.SelectMany(d => d.Endpoints)
                .OfType<RouteEndpoint>()
                .Where(e => e.RoutePattern.RawText!.StartsWith("/v1", StringComparison.Ordinal))
                .Select(e =>
                    $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} "
                    + e.RoutePattern.RawText!.Replace(":guid", string.Empty, StringComparison.Ordinal)
                ),
        ];

    public async ValueTask DisposeAsync()
    {
        Cliente.Dispose();
        await App.DisposeAsync().ConfigureAwait(false);
    }
}
