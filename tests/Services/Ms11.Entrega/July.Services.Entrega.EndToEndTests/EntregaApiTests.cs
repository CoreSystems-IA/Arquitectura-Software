using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Features.GenerarFicha.V1;
using July.Services.Entrega.Features.RecibirEvento.V1;
using July.Services.Entrega.Shared.Extensions;
using July.Services.Entrega.TestShared;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Entrega.EndToEndTests;

/// <summary>La API de MS-11 con dobles en sus puertos.</summary>
public sealed class EntregaApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms11-entrega";
    private const string Reglas = "/v1/reglas-prioridad";

    private readonly ReglasEnMemoria _reglas = new();
    private readonly FichasEnMemoria _fichas = new();
    private readonly FuentesFalsas _fuentes = new();
    private readonly SincronizacionesEnMemoria _entregas;
    private ApiEnMemoria _api = null!;

    public EntregaApiTests() => _entregas = new(_fichas);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddEntregaCasosDeUso();
                builder.Services.AddSingleton<IReglaRepositorio>(_reglas);
                builder.Services.AddSingleton<IFichaRepositorio>(_fichas);
                builder.Services.AddSingleton<IEventPublisher>(_fichas);
                builder.Services.AddSingleton<ISincronizacionRepositorio>(_entregas);
            },
            app =>
            {
                app.MapEntregaEndpoints();
                app.MapDefaultEndpoints();
            }
        );
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Publicar_y_consultar_los_criterios_cumple_el_contrato()
    {
        _api.Autenticar(Jefe());
        var publicada = await LeerAsync(await EnviarAsync(HttpMethod.Post, Reglas, Regla()));
        var vigente = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente"));
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Administrador, Audiencia));
        await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente"));
        _api.Autenticar(TokensPrueba.ParaServicio("ms12-asignacion", Audiencia));
        var deMs12 = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente"));

        vigente.GetRawText().Should().Be(publicada.GetRawText()).And.Be(deMs12.GetRawText());
        publicada
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo("idRegla", "version", "vigente", "parametros", "publicadoEn");
        deMs12.GetProperty("parametros").GetProperty("maxReactivaciones").GetString().Should().Be("2");
    }

    [Fact]
    public async Task La_ficha_la_leen_el_jefe_y_el_asesor_asignado()
    {
        var asesor = Guid.NewGuid();
        var lead = await ArmarAsync(asesor);
        var ruta = $"/v1/fichas/{lead}";

        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString()));
        var ficha = await LeerAsync(await EnviarAsync(HttpMethod.Get, ruta));
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia));
        var ajena = await EnviarAsync(HttpMethod.Get, ruta);
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: "sin-guid"));
        var sinSub = await EnviarAsync(HttpMethod.Get, ruta);
        _api.Autenticar(Jefe());
        var deJefe = await LeerAsync(await EnviarAsync(HttpMethod.Get, ruta));

        ficha.GetProperty("cedula").GetString().Should().Be(Datos.Cedula);
        ficha.GetProperty("resultado").GetString().Should().Be("APTO");
        ficha.GetProperty("condicionSocio").GetString().Should().Be("SOCIO");
        ficha.GetProperty("datosFaltantes").GetArrayLength().Should().Be(0);
        deJefe.GetRawText().Should().Be(ficha.GetRawText());
        await ajena.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS11.FICHA_NO_ENCONTRADA", Cancelacion);
        sinSub.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Sin_criterios_es_404_y_una_publicacion_invalida_400()
    {
        _api.Autenticar(Jefe());

        await (await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente")).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS11.SIN_REGLA",
            Cancelacion
        );
        await (
            await EnviarAsync(
                HttpMethod.Post,
                Reglas,
                new { idRegla = Guid.NewGuid(), parametros = Datos.Criterios(tibio: "NADA") }
            )
        ).DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS11.VALIDACION", Cancelacion);
    }

    [Fact]
    public async Task El_jefe_lista_los_envios_al_CRM_y_los_reintenta()
    {
        var lead = await ArmarAsync(Guid.NewGuid());
        var ruta = $"/v1/entregas/{lead}/reintento";
        _api.Autenticar(Jefe());

        var reintentada = await LeerAsync(await EnviarAsync(HttpMethod.Post, ruta));
        var listada = await LeerAsync(await EnviarAsync(HttpMethod.Get, "/v1/entregas?estado=PENDIENTE"));
        var todas = await LeerAsync(await EnviarAsync(HttpMethod.Get, "/v1/entregas"));
        var ajena = await EnviarAsync(HttpMethod.Post, $"/v1/entregas/{Guid.NewGuid()}/reintento");
        var estadoRaro = await EnviarAsync(HttpMethod.Get, "/v1/entregas?estado=OTRO");
        _entregas.Filas.Single().Cancelar(DateTimeOffset.UtcNow);
        var cancelada = await EnviarAsync(HttpMethod.Post, ruta);

        reintentada
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo("idLead", "estado", "idCrm", "intentos", "proximoIntento", "sincronizadoEn");
        listada.EnumerateArray().Single().GetProperty("estado").GetString().Should().Be("PENDIENTE");
        todas.GetArrayLength().Should().Be(1);
        await ajena.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS11.ENTREGA_NO_ENCONTRADA", Cancelacion);
        await estadoRaro.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS11.VALIDACION", Cancelacion);
        await cancelada.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS11.ENTREGA_CANCELADA", Cancelacion);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{mal")]
    [InlineData("null")]
    public async Task Un_cuerpo_no_valido_es_400_Problema(string cuerpo)
    {
        _api.Autenticar(Jefe());
        using var peticion = new HttpRequestMessage(HttpMethod.Post, Reglas)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };

        var respuesta = await _api.Cliente.SendAsync(peticion, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS11.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("POST", Reglas)]
    [InlineData("GET", Reglas + "/vigente")]
    [InlineData("GET", "/v1/fichas/11111111-1111-1111-1111-111111111111")]
    [InlineData("GET", "/v1/entregas")]
    [InlineData("POST", "/v1/entregas/11111111-1111-1111-1111-111111111111/reintento")]
    public async Task Sin_token_es_401_y_otro_servicio_o_rol_es_403(string metodo, string ruta)
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms12-asignacion", "otra"), HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms02-conversacion", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.Para(RolColaborador.Marketing, Audiencia), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(new HttpMethod(metodo), ruta, metodo == "POST" ? Regla() : null))
                .StatusCode.Should()
                .Be(esperado);
        }
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static string Jefe() => TokensPrueba.Para(RolColaborador.JefeComercial, Audiencia);

    private static object Regla() => new { idRegla = Guid.NewGuid(), parametros = Datos.Criterios() };

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private async Task<Guid> ArmarAsync(Guid asesor)
    {
        var reloj = TimeProvider.System;
        var evento = Datos.Precalificado();
        var recibir = new RecibirEventoManejador(_fichas, reloj);
        await recibir.HandleAsync(new(evento), Cancelacion);
        await recibir.HandleAsync(
            new(new AsesorAsignado(evento.IdLead, asesor, Guid.NewGuid(), Datos.Ahora, Datos.Ahora)),
            Cancelacion
        );
        await new GenerarFichaManejador(
            _fichas,
            _reglas,
            _fuentes,
            _fuentes,
            _fuentes,
            _fuentes,
            _entregas,
            _fichas,
            reloj,
            Datos.Cifrador(),
            NullLogger<GenerarFichaManejador>.Instance
        ).HandleAsync(new(evento.IdLead), Cancelacion);
        return evento.IdLead;
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        _api.EnviarAsync(metodo, ruta, cuerpo, Cancelacion);
}
