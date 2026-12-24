using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Shared.Extensions;
using July.Services.Precalificaciones.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Precalificaciones.EndToEndTests;

/// <summary>La API de MS-09 con dobles en sus puertos.</summary>
public sealed class PrecalificacionApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms09-precalificacion";
    private const string Reglas = "/v1/reglas-precalificacion";
    private const string Precalificaciones = "/v1/precalificaciones";

    private readonly ReglasEnMemoria _reglas = new();
    private readonly OutboxEnMemoria _outbox = new();
    private readonly FuentesFalsas _fuentes = FuentesFalsas.Confirmada(cuota: 200);
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddPrecalificacionCasosDeUso();
                builder.Services.AddSingleton<IReglaRepositorio>(_reglas);
                builder.Services.AddSingleton<IEmisiones>(_outbox);
                builder.Services.AddSingleton<IEventPublisher>(_outbox);
                builder.Services.AddSingleton<ISolicitudes>(_fuentes);
                builder.Services.AddSingleton<ISimulaciones>(_fuentes);
                builder.Services.AddSingleton<IProspectos>(_fuentes);
            },
            app =>
            {
                app.MapPrecalificacionEndpoints();
                app.MapDefaultEndpoints();
            }
        );
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task El_recorrido_completo_cumple_el_contrato()
    {
        _api.Autenticar(Comite());
        var publicada = await LeerAsync(await EnviarAsync(HttpMethod.Post, Reglas, Regla()));
        var vigente = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente"));
        Como("ms02-conversacion");
        var leida = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente"));
        var resultado = await LeerAsync(await PrecalificarAsync());

        vigente.GetRawText().Should().Be(publicada.GetRawText()).And.Be(leida.GetRawText());
        publicada
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo(
                "idRegla",
                "version",
                "vigente",
                "porcentajeMaximoCuota",
                "edadMinima",
                "edadMaxima",
                "umbralRevision",
                "publicadoEn"
            );
        resultado
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo(
                "resultado",
                "capacidadPago",
                "resultadoCondicionado",
                "factores",
                "explicacion",
                "versionReglas",
                "numeroCasoRevision"
            );
        resultado.GetProperty("resultado").GetString().Should().Be("A_REVISAR");
        resultado.GetProperty("numeroCasoRevision").GetString().Should().StartWith("REV-");
        _outbox.Eventos.Should().HaveCount(3);
    }

    [Theory]
    [InlineData(Reglas, "{}")]
    [InlineData(Reglas, "{mal")]
    [InlineData(Reglas, "null")]
    [InlineData(Precalificaciones, "{}")]
    [InlineData(Precalificaciones, "null")]
    public async Task Un_cuerpo_no_valido_es_400_Problema(string ruta, string cuerpo)
    {
        _api.Autenticar(ruta == Reglas ? Comite() : TokensPrueba.ParaServicio("ms02-conversacion", Audiencia));
        using var peticion = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };

        var respuesta = await _api.Cliente.SendAsync(peticion, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS09.VALIDACION", Cancelacion);
    }

    [Fact]
    public async Task Sin_regla_404_o_409_solicitud_ausente_404_y_servicio_caido_503()
    {
        Como("ms02-conversacion");
        await (await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente")).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS09.SIN_REGLA",
            Cancelacion
        );
        await (await PrecalificarAsync()).DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS09.SIN_REGLA", Cancelacion);
        await (await PrecalificarAsync(Guid.NewGuid())).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS09.SOLICITUD_NO_ENCONTRADA",
            Cancelacion
        );
        _fuentes.Caido = "MS07";
        await (await PrecalificarAsync()).DebeSerProblemaAsync(
            HttpStatusCode.ServiceUnavailable,
            "MS09.MS07_NO_DISPONIBLE",
            Cancelacion
        );
    }

    [Theory]
    [InlineData("POST", Reglas)]
    [InlineData("GET", Reglas + "/vigente")]
    [InlineData("POST", Precalificaciones)]
    public async Task Sin_token_es_401_y_otro_servicio_o_rol_es_403(string metodo, string ruta)
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms02-conversacion", "otra"), HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms06-solicitud", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(new HttpMethod(metodo), ruta, metodo == "POST" ? new { } : null))
                .StatusCode.Should()
                .Be(esperado);
        }
    }

    [Fact]
    public async Task Ni_MS02_publica_reglas_ni_el_Comite_precalifica()
    {
        Como("ms02-conversacion");
        (await EnviarAsync(HttpMethod.Post, Reglas, Regla())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        _api.Autenticar(Comite());
        (await PrecalificarAsync()).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static string Comite() => TokensPrueba.Para(RolColaborador.ComiteCredito, Audiencia);

    private static object Regla() =>
        new
        {
            idRegla = Guid.NewGuid(),
            porcentajeMaximoCuota = 0.15,
            edadMinima = 18,
            edadMaxima = 75,
            umbralRevision = 0.9,
        };

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private void Como(string servicio) => _api.Autenticar(TokensPrueba.ParaServicio(servicio, Audiencia));

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        _api.EnviarAsync(metodo, ruta, cuerpo, Cancelacion);

    private Task<HttpResponseMessage> PrecalificarAsync(Guid? solicitud = null) =>
        EnviarAsync(HttpMethod.Post, Precalificaciones, new { idSolicitud = solicitud ?? _fuentes.IdSolicitud });
}
