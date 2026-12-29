using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Shared.Extensions;
using July.Services.Simulaciones.TestShared;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Simulaciones.EndToEndTests;

/// <summary>La API de MS-07 con dobles en sus puertos.</summary>
public sealed class SimulacionApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms07-simulacion";
    private const string Ruta = "/v1/simulaciones";

    private readonly PublicadorEnMemoria _publicador = new();
    private readonly CatalogoFalso _lineas = new();
    private RepositorioEnMemoria _repositorio = null!;
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _repositorio = new(_publicador);
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddSimulacionCasosDeUso();
                builder.Services.AddSingleton<ISimulacionRepositorio>(_repositorio);
                builder.Services.AddSingleton<ICatalogoLineas>(_lineas);
                builder.Services.AddSingleton<IEventPublisher>(_publicador);
            },
            app =>
            {
                app.MapSimulacionEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        Como("ms02-conversacion");
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task El_recorrido_completo_cumple_el_contrato()
    {
        var (id, solicitud) = (Guid.NewGuid(), Guid.NewGuid());

        var creada = await LeerAsync(await CalcularAsync(id, solicitud, 5000, 24));
        var leida = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}"));
        var tabla = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}/amortizacion"));
        var alternativa = await LeerAsync(
            await EnviarAsync(
                HttpMethod.Post,
                $"{Ruta}/{id}/alternativa",
                new { idSimulacion = Guid.NewGuid(), capacidadPago = 180 }
            )
        );
        var ninguna = await LeerAsync(
            await EnviarAsync(
                HttpMethod.Post,
                $"{Ruta}/{id}/alternativa",
                new { idSimulacion = Guid.NewGuid(), capacidadPago = 1 }
            )
        );
        var todas = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}?solicitud={solicitud}"));

        leida.GetRawText().Should().Be(creada.GetRawText());
        creada
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo(
                "idSimulacion",
                "idSolicitud",
                "idLineaVersion",
                "linea",
                "versionLinea",
                "origen",
                "monto",
                "plazo",
                "tasa",
                "cuotaMensual",
                "intereses",
                "seguros",
                "cargos",
                "totalPagar",
                "calculadaEn"
            );
        creada.GetProperty("origen").GetString().Should().Be("SOLICITADA");
        tabla.GetArrayLength().Should().Be(24);
        tabla[0]
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo("numero", "cuota", "capital", "interes", "saldo");
        alternativa.GetProperty("simulacion").GetProperty("origen").GetString().Should().Be("SUGERIDA");
        ninguna.GetProperty("simulacion").ValueKind.Should().Be(JsonValueKind.Null);
        todas.GetArrayLength().Should().Be(2);
    }

    [Theory]
    [InlineData("", "{}")]
    [InlineData("", "{mal")]
    [InlineData("", "null")]
    [InlineData("", "{\"monto\":\"mucho\"}")]
    [InlineData("/{id}/alternativa", "{}")]
    [InlineData("/{id}/alternativa", "null")]
    public async Task Un_cuerpo_no_valido_es_400_Problema(string resto, string cuerpo)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, Ruta + Con(resto))
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };

        var respuesta = await _api.Cliente.SendAsync(peticion, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS07.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?solicitud=x")]
    public async Task Listar_sin_solicitud_valida_es_400(string consulta)
    {
        var respuesta = await EnviarAsync(HttpMethod.Get, Ruta + consulta);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS07.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("GET", "/{id}")]
    [InlineData("GET", "/{id}/amortizacion")]
    [InlineData("POST", "/{id}/alternativa")]
    public async Task Una_simulacion_que_no_existe_es_404(string metodo, string resto)
    {
        var cuerpo = metodo == "POST" ? new { idSimulacion = Guid.NewGuid(), capacidadPago = 1 } : null;

        var respuesta = await EnviarAsync(new HttpMethod(metodo), Ruta + Con(resto), cuerpo);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS07.SIMULACION_NO_ENCONTRADA", Cancelacion);
    }

    [Fact]
    public async Task Los_conflictos_son_409_y_MS08_caido_es_503()
    {
        var fuera = await CalcularAsync(Guid.NewGuid(), Guid.NewGuid(), 100, 24);
        await fuera.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS07.FUERA_DE_RANGO", Cancelacion);
        _lineas.Linea = null;
        var retirada = await CalcularAsync(Guid.NewGuid(), Guid.NewGuid(), 5000, 24);
        await retirada.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS07.LINEA_NO_VIGENTE", Cancelacion);
        _lineas.Caido = true;
        var caido = await CalcularAsync(Guid.NewGuid(), Guid.NewGuid(), 5000, 24);
        await caido.DebeSerProblemaAsync(HttpStatusCode.ServiceUnavailable, "MS07.CATALOGO_NO_DISPONIBLE", Cancelacion);
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("GET", "?solicitud={id}")]
    [InlineData("GET", "/{id}")]
    [InlineData("GET", "/{id}/amortizacion")]
    [InlineData("POST", "/{id}/alternativa")]
    public async Task Sin_token_es_401_y_otro_servicio_o_rol_es_403(string metodo, string resto)
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms02-conversacion", "otra"), HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms05-leads", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(new HttpMethod(metodo), Ruta + Con(resto), new { })).StatusCode.Should().Be(esperado);
        }
    }

    [Theory]
    [InlineData("ms06-solicitud")]
    [InlineData("ms09-precalificacion")]
    [InlineData("ms11-entrega")]
    public async Task MS06_y_MS09_solo_leen_una_simulacion(string servicio)
    {
        var s = Datos.Simulacion();
        _repositorio.Sembrar(s);
        Como(servicio);

        (await EnviarAsync(HttpMethod.Get, $"{Ruta}/{s.IdSimulacion}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await EnviarAsync(HttpMethod.Get, $"{Ruta}/{s.IdSimulacion}/amortizacion"))
            .StatusCode.Should()
            .Be(HttpStatusCode.Forbidden);
        (await CalcularAsync(Guid.NewGuid(), Guid.NewGuid(), 5000, 24))
            .StatusCode.Should()
            .Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static string Con(string resto) =>
        resto.Replace("{id}", Guid.NewGuid().ToString(), StringComparison.Ordinal);

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private void Como(string servicio) => _api.Autenticar(TokensPrueba.ParaServicio(servicio, Audiencia));

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        _api.EnviarAsync(metodo, ruta, cuerpo, Cancelacion);

    private Task<HttpResponseMessage> CalcularAsync(Guid id, Guid solicitud, decimal monto, int plazo) =>
        EnviarAsync(
            HttpMethod.Post,
            Ruta,
            new
            {
                idSimulacion = id,
                idSolicitud = solicitud,
                linea = "MICRO",
                monto,
                plazo,
            }
        );
}
