using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Leads.Contracts;
using July.Services.Leads.Shared.Extensions;
using July.Services.Leads.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Leads.EndToEndTests;

/// <summary>La API de MS-05 con dobles en sus puertos.</summary>
public sealed class LeadsApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms05-leads";
    private const string Ruta = "/v1/leads";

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
                builder.Services.AddLeadsCasosDeUso();
                builder.Services.AddSingleton<ILeadRepositorio>(new RepositorioEnMemoria(_publicador));
                builder.Services.AddSingleton<IEventPublisher>(_publicador);
                builder.Services.AddSingleton<ICatalogoLineas>(new CatalogoFalso());
            },
            app =>
            {
                app.MapLeadsEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        _api.Autenticar(TokensPrueba.ParaServicio("ms02-conversacion", Audiencia));
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Registrar_devuelve_el_numero_de_seguimiento_y_repetir_devuelve_el_mismo()
    {
        var cuerpo = Cuerpo(Guid.NewGuid(), Guid.NewGuid());

        var primero = await LeerAsync(await EnviarAsync(cuerpo));
        var segundo = await LeerAsync(await EnviarAsync(cuerpo));

        primero.GetProperty("idLead").GetGuid().Should().NotBeEmpty();
        primero.GetProperty("numeroSeguimiento").GetString().Should().StartWith("PJL-");
        primero.GetProperty("estado").GetString().Should().Be("NUEVO");
        segundo.GetRawText().Should().Be(primero.GetRawText());
        _publicador.Eventos.Should().HaveCount(1);
    }

    [Fact]
    public async Task La_conversacion_de_otro_prospecto_es_409_Problema()
    {
        var conversacion = Guid.NewGuid();
        await EnviarAsync(Cuerpo(Guid.NewGuid(), conversacion));

        var respuesta = await EnviarAsync(Cuerpo(Guid.NewGuid(), conversacion));

        await respuesta.DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS05.CONVERSACION_DE_OTRO_PROSPECTO",
            Cancelacion
        );
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{mal")]
    [InlineData("null")]
    [InlineData("{\"idProspecto\":\"no-es-guid\"}")]
    [InlineData(
        "{\"idProspecto\":\"11111111-1111-1111-1111-111111111111\","
            + "\"idConversacion\":\"11111111-1111-1111-1111-111111111111\",\"linea\":\"MICRO\",\"necesidad\":\" \"}"
    )]
    public async Task Una_peticion_no_valida_es_400_Problema(string cuerpo)
    {
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        var respuesta = await _api.Cliente.PostAsync(new Uri(Ruta, UriKind.Relative), contenido, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS05.VALIDACION", Cancelacion);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_token_es_401_y_con_rol_del_panel_u_otro_servicio_es_403()
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.ParaServicio("ms09-precalificacion", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.ParaServicio("ms02-conversacion", "otra-audiencia"), HttpStatusCode.Unauthorized),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(Cuerpo(Guid.NewGuid(), Guid.NewGuid()))).StatusCode.Should().Be(esperado);
        }

        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task La_captura_y_la_linea_cambian_el_lead_registrado()
    {
        var lead = await LeerAsync(await EnviarAsync(Cuerpo(Guid.NewGuid(), Guid.NewGuid())));
        var ruta = $"{Ruta}/{lead.GetProperty("idLead").GetGuid()}";

        var captura = await LeerAsync(await _api.EnviarAsync(HttpMethod.Post, $"{ruta}/captura", null, Cancelacion));
        var linea = await LeerAsync(
            await _api.EnviarAsync(HttpMethod.Put, $"{ruta}/linea", new { linea = "CONSUMO" }, Cancelacion)
        );
        var noVigente = await _api.EnviarAsync(HttpMethod.Put, $"{ruta}/linea", new { linea = "NADA" }, Cancelacion);
        var sinLinea = await _api.EnviarAsync(
            HttpMethod.Put,
            $"{ruta}/linea",
            new { linea = string.Empty },
            Cancelacion
        );

        captura.GetProperty("estado").GetString().Should().Be("EN_CAPTURA");
        linea.GetProperty("estado").GetString().Should().Be("EN_CAPTURA");
        await noVigente.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS05.LINEA_NO_VIGENTE", Cancelacion);
        await sinLinea.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS05.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("POST", "captura")]
    [InlineData("PUT", "linea")]
    public async Task Las_rutas_del_flujo_2_exigen_el_token_de_MS02(string metodo, string accion)
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.ParaServicio("ms09-precalificacion", Audiencia), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            var respuesta = await _api.EnviarAsync(
                new HttpMethod(metodo),
                $"{Ruta}/{Guid.NewGuid()}/{accion}",
                new { linea = "CONSUMO" },
                Cancelacion
            );
            respuesta.StatusCode.Should().Be(esperado);
        }
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static object Cuerpo(Guid prospecto, Guid conversacion) =>
        new
        {
            idProspecto = prospecto,
            idConversacion = conversacion,
            linea = Datos.Linea,
            necesidad = Datos.Necesidad,
        };

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private Task<HttpResponseMessage> EnviarAsync(object cuerpo) =>
        _api.EnviarAsync(HttpMethod.Post, Ruta, cuerpo, Cancelacion);
}
