using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Shared.Extensions;
using July.Services.Catalogo.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Catalogo.EndToEndTests;

/// <summary>La API de MS-08 con dobles en sus puertos.</summary>
public sealed class CatalogoApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms08-catalogo";
    private const string Ruta = "/v1/lineas-credito";

    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RepositorioEnMemoria _repositorio = new RepositorioEnMemoria().ConTasa("MICRO", 0.16m);
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private static string TokenProductos =>
        TokensPrueba.Para(RolColaborador.ProductosCredito, Audiencia, sujeto: Datos.Productos.ToString());

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddCatalogoCasosDeUso();
                builder.Services.AddSingleton<ILineaRepositorio>(_repositorio);
                builder.Services.AddSingleton<IEventPublisher>(_publicador);
            },
            app =>
            {
                app.MapCatalogoEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        _api.Autenticar(TokenProductos);
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Publicar_y_consultar_devuelve_el_contrato_completo()
    {
        var cuerpo = Datos.Peticion();
        var publicado = await LeerAsync(await PublicarAsync(Cuerpo(cuerpo.IdLineaVersion!.Value)));
        var repetido = await LeerAsync(await PublicarAsync(Cuerpo(cuerpo.IdLineaVersion!.Value)));

        var lista = await LeerAsync(await ObtenerAsync(Ruta));
        var una = await LeerAsync(await ObtenerAsync($"{Ruta}/MICRO"));

        repetido.GetRawText().Should().Be(publicado.GetRawText());
        _publicador.Eventos.Should().HaveCount(1);
        lista.GetArrayLength().Should().Be(1);
        lista[0].GetRawText().Should().Be(una.GetRawText());
        una.EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo(
                "codigo",
                "nombre",
                "palabrasClave",
                "idLineaVersion",
                "version",
                "tasa",
                "plazos",
                "montoMinimo",
                "montoMaximo",
                "seguroTasaMensual",
                "cargosFijos",
                "requisitos",
                "requisitosAfiliacion"
            );
        una.GetProperty("tasa").GetDecimal().Should().Be(0.16m);
    }

    [Fact]
    public async Task Las_condiciones_y_los_requisitos_se_consultan_desde_la_conversacion()
    {
        _repositorio.Sembrar(Datos.Version());

        var vale = await LeerAsync(await ObtenerAsync($"{Ruta}/MICRO/condiciones?monto=1000&plazo=12"));
        var fuera = await LeerAsync(await ObtenerAsync($"{Ruta}/MICRO/condiciones?monto=100"));
        var requisitos = await LeerAsync(await ObtenerAsync($"{Ruta}/MICRO/requisitos?condicion=POR_VERIFICAR"));

        vale.GetProperty("motivo").ValueKind.Should().Be(JsonValueKind.Null);
        vale.GetProperty("linea").GetProperty("codigo").GetString().Should().Be("MICRO");
        fuera.GetProperty("motivo").GetString().Should().Be("El monto para Microcrédito va de 500 a 20000 dólares.");
        requisitos.GetArrayLength().Should().Be(3);
    }

    [Theory]
    [InlineData("/MICRO/condiciones")]
    [InlineData("/MICRO/condiciones?monto=abc")]
    [InlineData("/MICRO/condiciones?monto=1000&plazo=doce")]
    [InlineData("/MICRO/requisitos")]
    [InlineData("/MICRO/requisitos?condicion=socio")]
    public async Task Una_consulta_no_valida_es_400_Problema(string ruta)
    {
        var respuesta = await ObtenerAsync(Ruta + ruta);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS08.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("/NADA")]
    [InlineData("/NADA/condiciones?monto=1")]
    [InlineData("/NADA/requisitos?condicion=SOCIO")]
    public async Task A8_una_linea_no_vigente_es_404(string ruta)
    {
        var respuesta = await ObtenerAsync(Ruta + ruta);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS08.LINEA_NO_VIGENTE", Cancelacion);
    }

    [Theory]
    [InlineData("0.25")]
    [InlineData("null")]
    public async Task La_tasa_no_se_edita_en_el_catalogo(string tasa)
    {
        var cuerpo = JsonSerializer.Serialize(Cuerpo(Guid.NewGuid()));
        using var contenido = new StringContent(
            cuerpo[..^1] + $",\"Tasa\":{tasa}}}",
            Encoding.UTF8,
            "application/json"
        );

        var respuesta = await _api.Cliente.PostAsync(new Uri(Ruta, UriKind.Relative), contenido, Cancelacion);
        var texto = await respuesta.Content.ReadAsStringAsync(Cancelacion);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        texto.Should().Contain("base de conocimiento");
        _publicador.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{mal")]
    [InlineData("null")]
    public async Task Un_cuerpo_no_valido_es_400_Problema(string cuerpo)
    {
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        var respuesta = await _api.Cliente.PostAsync(new Uri(Ruta, UriKind.Relative), contenido, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS08.VALIDACION", Cancelacion);
    }

    [Fact]
    public async Task Sin_tasa_es_409_Problema()
    {
        var respuesta = await PublicarAsync(Cuerpo(Guid.NewGuid(), "CONSUMO"));

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS08.SIN_TASA", Cancelacion);
    }

    [Theory]
    [InlineData("ms02-conversacion", HttpStatusCode.OK)]
    [InlineData("ms03-comprension", HttpStatusCode.OK)]
    [InlineData("ms05-leads", HttpStatusCode.OK)]
    [InlineData("ms06-solicitud", HttpStatusCode.OK)]
    [InlineData("ms07-simulacion", HttpStatusCode.OK)]
    [InlineData("ms04-prospectos", HttpStatusCode.Forbidden)]
    public async Task Leen_los_servicios_de_la_lista_y_ninguno_publica(string servicio, HttpStatusCode lectura)
    {
        _api.Autenticar(TokensPrueba.ParaServicio(servicio, Audiencia));

        (await ObtenerAsync(Ruta)).StatusCode.Should().Be(lectura);
        (await PublicarAsync(Cuerpo(Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_token_es_401_y_otro_rol_del_panel_es_403()
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.Para(RolColaborador.ProductosCredito, "otra"), HttpStatusCode.Unauthorized),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await ObtenerAsync(Ruta)).StatusCode.Should().Be(esperado);
            (await ObtenerAsync($"{Ruta}/MICRO/condiciones?monto=1")).StatusCode.Should().Be(esperado);
            (await PublicarAsync(Cuerpo(Guid.NewGuid()))).StatusCode.Should().Be(esperado);
        }

        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static object Cuerpo(Guid id, string codigo = "MICRO") =>
        new
        {
            idLineaVersion = id,
            codigo,
            nombre = "Microcrédito",
            montoMinimo = 500,
            montoMaximo = 20000,
            plazos = new[] { 6, 12 },
            palabrasClave = new[] { "negocio" },
            requisitos = new[] { "Cédula" },
        };

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private Task<HttpResponseMessage> ObtenerAsync(string ruta) =>
        _api.EnviarAsync(HttpMethod.Get, ruta, null, Cancelacion);

    private Task<HttpResponseMessage> PublicarAsync(object cuerpo) =>
        _api.EnviarAsync(HttpMethod.Post, Ruta, cuerpo, Cancelacion);
}
