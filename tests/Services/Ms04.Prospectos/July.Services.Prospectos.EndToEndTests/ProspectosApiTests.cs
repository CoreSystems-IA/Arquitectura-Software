using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Shared.Extensions;
using July.Services.Prospectos.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Prospectos.EndToEndTests;

/// <summary>La API de MS-04 con dobles en sus puertos.</summary>
public sealed class ProspectosApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms04-prospectos";
    private const string Base = "/v1/prospectos";

    private readonly RepositorioEnMemoria _repositorio = new();
    private readonly CoreFalso _core = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddProspectosCasosDeUso();
                builder.Services.AddSingleton<IProspectoRepositorio>(_repositorio);
                builder.Services.AddSingleton<ISistemaCore>(_core);
                builder.Services.AddSingleton<IEventPublisher>(new PublicadorEnMemoria());
            },
            app =>
            {
                app.MapProspectosEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        Como("ms02-conversacion");
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task El_recorrido_completo_responde_200_con_los_valores_de_CLS_01()
    {
        _core.Condicion = CondicionSocio.Socio;
        _core.FechaIngreso = new DateOnly(2016, 8, 9);
        var id = Guid.NewGuid();
        var cedula = Datos.Cedula();

        var alta = await LeerAsync(await EnviarAsync(HttpMethod.Post, Base, new { idProspecto = id, canal = "WEB" }));
        var consentimiento = await LeerAsync(
            await EnviarAsync(
                HttpMethod.Post,
                $"{Base}/{id}/consentimiento",
                new { aceptado = true, versionAviso = Datos.Version }
            )
        );
        var identidad = await LeerAsync(
            await EnviarAsync(HttpMethod.Patch, $"{Base}/{id}/identidad", new { nombres = "Ana", cedula })
        );
        var socio = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{Base}/{id}/consulta-socio"));
        var lectura = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Base}/{id}"));

        alta.GetProperty("condicionSocio").GetString().Should().Be("POR_VERIFICAR");
        consentimiento.GetProperty("consentimientoAceptado").GetBoolean().Should().BeTrue();
        consentimiento.GetProperty("canal").GetString().Should().Be("WEB");
        identidad.GetProperty("cedulaOrigen").GetString().Should().Be("DECLARADO");
        socio.GetProperty("condicionSocio").GetString().Should().Be("SOCIO");
        socio.GetProperty("fechaIngresoSocio").GetString().Should().Be("2016-08-09");
        lectura.GetProperty("cedula").GetString().Should().Be(cedula);
        lectura.GetProperty("versionAviso").GetString().Should().Be(Datos.Version);
    }

    [Theory]
    [InlineData("POST", "", "{\"idProspecto\":\"00000000-0000-0000-0000-000000000000\",\"canal\":\"WEB\"}")]
    [InlineData("POST", "", "{\"idProspecto\":\"no-es-guid\",\"canal\":\"WEB\"}")]
    [InlineData("POST", "", "{\"idProspecto\":\"11111111-1111-1111-1111-111111111111\",\"canal\":\"SMS\"}")]
    [InlineData("POST", "", "{mal")]
    [InlineData("POST", "/{id}/consentimiento", "{}")]
    [InlineData("POST", "/{id}/consentimiento", "{\"aceptado\":\"si\",\"versionAviso\":\"v1\"}")]
    [InlineData("PATCH", "/{id}/identidad", "{}")]
    [InlineData("PATCH", "/{id}/identidad", "{\"cedula\":\"123\"}")]
    public async Task Una_peticion_no_valida_es_400_Problema(string metodo, string ruta, string cuerpo)
    {
        using var peticion = new HttpRequestMessage(
            new HttpMethod(metodo),
            Base + ruta.Replace("{id}", Guid.NewGuid().ToString(), StringComparison.Ordinal)
        )
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };

        var respuesta = await _api.Cliente.SendAsync(peticion, Cancelacion);

        await DebeSerProblemaAsync(respuesta, HttpStatusCode.BadRequest, "MS04.VALIDACION");
    }

    [Theory]
    [InlineData("POST", "/consentimiento")]
    [InlineData("PATCH", "/identidad")]
    [InlineData("POST", "/consulta-socio")]
    [InlineData("GET", "")]
    public async Task Un_prospecto_que_no_existe_es_404_Problema(string metodo, string ruta)
    {
        object? cuerpo = ruta switch
        {
            "/consentimiento" => new { aceptado = true, versionAviso = Datos.Version },
            "/identidad" => new { nombres = "Ana" },
            _ => null,
        };

        var respuesta = await EnviarAsync(new HttpMethod(metodo), $"{Base}/{Guid.NewGuid()}{ruta}", cuerpo);

        await DebeSerProblemaAsync(respuesta, HttpStatusCode.NotFound, "MS04.PROSPECTO_NO_ENCONTRADO");
    }

    [Theory]
    [InlineData("PATCH", "/identidad")]
    [InlineData("POST", "/consulta-socio")]
    public async Task Sin_consentimiento_es_409_Problema(string metodo, string ruta)
    {
        var prospecto = Datos.Whatsapp();
        _repositorio.Agregar(prospecto);

        var respuesta = await EnviarAsync(
            new HttpMethod(metodo),
            $"{Base}/{prospecto.IdProspecto}{ruta}",
            metodo == "PATCH" ? new { nombres = "Ana" } : null
        );

        await DebeSerProblemaAsync(respuesta, HttpStatusCode.Conflict, "MS04.SIN_CONSENTIMIENTO");
    }

    [Fact]
    public async Task Si_el_core_no_responde_la_identidad_es_502_Problema()
    {
        _core.Falla = true;
        var prospecto = Datos.ConConsentimiento();
        _repositorio.Agregar(prospecto);

        var respuesta = await EnviarAsync(
            HttpMethod.Patch,
            $"{Base}/{prospecto.IdProspecto}/identidad",
            new { cedula = Datos.Cedula() }
        );

        await DebeSerProblemaAsync(respuesta, HttpStatusCode.BadGateway, "MS04.CORE_NO_DISPONIBLE");
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("POST", "/{id}/consentimiento")]
    [InlineData("PATCH", "/{id}/identidad")]
    [InlineData("POST", "/{id}/consulta-socio")]
    [InlineData("GET", "/{id}")]
    public async Task Sin_token_es_401_y_con_rol_del_panel_u_otro_servicio_es_403(string metodo, string ruta)
    {
        var direccion = Base + ruta.Replace("{id}", Guid.NewGuid().ToString(), StringComparison.Ordinal);
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.ParaServicio("ms05-leads", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.ParaServicio("ms02-conversacion", "otra-audiencia"), HttpStatusCode.Unauthorized),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            var respuesta = await EnviarAsync(new HttpMethod(metodo), direccion);
            respuesta.StatusCode.Should().Be(esperado);
        }
    }

    [Fact]
    public async Task MS09_solo_puede_leer()
    {
        var prospecto = Datos.ConConsentimiento(Datos.Whatsapp());
        _repositorio.Agregar(prospecto);
        Como("ms09-precalificacion");

        (await EnviarAsync(HttpMethod.Get, $"{Base}/{prospecto.IdProspecto}"))
            .StatusCode.Should()
            .Be(HttpStatusCode.OK);
        (await EnviarAsync(HttpMethod.Post, $"{Base}/{prospecto.IdProspecto}/consulta-socio"))
            .StatusCode.Should()
            .Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato()
    {
        var mapeados = ((IEndpointRouteBuilder)_api.App)
            .DataSources.SelectMany(d => d.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/v1", StringComparison.Ordinal))
            .Select(e =>
                $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} "
                + e.RoutePattern.RawText!.Replace(":guid", string.Empty, StringComparison.Ordinal)
            );

        mapeados.Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));
    }

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private static async Task DebeSerProblemaAsync(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo)
    {
        respuesta.StatusCode.Should().Be(estado);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
        problema.GetProperty("codigo").GetString().Should().Be(codigo);
        problema.GetProperty("status").GetInt32().Should().Be((int)estado);
        problema.TryGetProperty("type", out _).Should().BeTrue();
        problema.TryGetProperty("title", out _).Should().BeTrue();
    }

    private void Como(string servicio) => _api.Autenticar(TokensPrueba.ParaServicio(servicio, Audiencia));

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta)
        {
            Content = cuerpo is null ? null : JsonContent.Create(cuerpo),
        };
        return await _api.Cliente.SendAsync(peticion, Cancelacion);
    }
}
