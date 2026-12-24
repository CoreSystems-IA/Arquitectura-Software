using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Comprension.Features.DetectarIntencion.V1;
using July.Services.Comprension.Shared.Extensions;
using July.Services.Comprension.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Comprension.EndToEndTests;

/// <summary>La API de MS-03 con dobles en sus puertos.</summary>
public sealed class ComprensionApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms03-comprension";
    private const string Ruta = "/v1/intenciones";

    private readonly LlmFalso _llm = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddComprensionCasosDeUso();
                builder.Services.AddSingleton<IChatClient>(_llm);
                builder.Services.AddSingleton<ICatalogoLineas>(new CatalogoEnMemoria());
                builder.Services.AddSingleton<IEventPublisher>(_publicador);
            },
            app =>
            {
                app.MapComprensionEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        _api.Autenticar(TokensPrueba.ParaServicio("ms02-conversacion", Audiencia));
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Detectar_devuelve_la_intencion_y_los_valores()
    {
        _llm.Responder = _ => Task.FromResult(Datos.Respuesta(monto: "5000", plazo: "24", destino: "mercadería"));

        var respuesta = await EnviarAsync(Cuerpo("5000 para mi negocio a 24 meses"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
        json.GetProperty("intencion").GetString().Should().Be("CREDITO");
        json.GetProperty("lineaCodigo").GetString().Should().Be("MICRO");
        json.GetProperty("monto").GetDecimal().Should().Be(5000);
        json.GetProperty("plazo").GetInt32().Should().Be(24);
        json.GetProperty("destino").GetString().Should().Be("mercadería");
    }

    [Fact]
    public async Task Un_fallo_del_modelo_sigue_siendo_200_DESCONOCIDA()
    {
        _llm.Responder = _ => throw new HttpRequestException("caído");

        var respuesta = await EnviarAsync(Cuerpo("hola"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
        json.GetProperty("intencion").GetString().Should().Be(ValorCls.De(Intencion.Desconocida));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{mal")]
    [InlineData("null")]
    [InlineData("{\"idConversacion\":\"no-es-guid\",\"texto\":\"hola\"}")]
    [InlineData("{\"idConversacion\":\"11111111-1111-1111-1111-111111111111\",\"texto\":\" \"}")]
    public async Task Una_peticion_no_valida_es_400_Problema(string cuerpo)
    {
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        var respuesta = await _api.Cliente.PostAsync(new Uri(Ruta, UriKind.Relative), contenido, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS03.VALIDACION", Cancelacion);
        _llm.Mensajes.Should().BeEmpty();
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Un_texto_de_mas_de_4096_es_400()
    {
        var respuesta = await EnviarAsync(Cuerpo(new string('a', 4097)));

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS03.VALIDACION", Cancelacion);
    }

    [Fact]
    public async Task Sin_token_es_401_y_con_rol_del_panel_u_otro_servicio_es_403()
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.ParaServicio("ms01-canales", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.ParaServicio("ms02-conversacion", "otra-audiencia"), HttpStatusCode.Unauthorized),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(Cuerpo("hola"))).StatusCode.Should().Be(esperado);
        }

        _llm.Mensajes.Should().BeEmpty();
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static object Cuerpo(string texto) => new { idConversacion = Guid.NewGuid(), texto };

    private Task<HttpResponseMessage> EnviarAsync(object cuerpo) =>
        _api.EnviarAsync(HttpMethod.Post, Ruta, cuerpo, Cancelacion);
}
