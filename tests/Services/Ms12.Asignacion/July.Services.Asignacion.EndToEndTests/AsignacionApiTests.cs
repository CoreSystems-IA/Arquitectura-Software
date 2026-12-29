using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Shared.Extensions;
using July.Services.Asignacion.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Asignacion.EndToEndTests;

/// <summary>La API de MS-12 con dobles en sus puertos.</summary>
public sealed class AsignacionApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms12-asignacion";
    private const string Reglas = "/v1/reglas-enrutamiento";
    private const string Lead = "/v1/asignaciones/11111111-1111-1111-1111-111111111111";

    private readonly AsignacionesEnMemoria _e = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddAsignacionCasosDeUso();
                builder.Services.AddSingleton(Datos.Cifrador());
                builder.Services.AddSingleton<IAsignacionRepositorio>(_e);
                builder.Services.AddSingleton<IColaboradorRepositorio>(_e);
                builder.Services.AddSingleton<IReglaRepositorio>(_e);
                builder.Services.AddSingleton<IEventPublisher>(_e);
            },
            app =>
            {
                app.MapAsignacionEndpoints();
                app.MapDefaultEndpoints();
            }
        );
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task El_recorrido_por_la_API_cumple_el_contrato()
    {
        var asesor = Guid.NewGuid();
        var tokenAsesor = TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString());

        _api.Autenticar(TokensPrueba.Para(RolColaborador.Administrador, Audiencia));
        var perfil = await LeerAsync(await EnviarAsync(HttpMethod.Put, $"/v1/colaboradores/{asesor}", Perfil()));
        _api.Autenticar(tokenAsesor);
        var disponible = await LeerAsync(
            await EnviarAsync(HttpMethod.Put, "/v1/asesores/yo/disponibilidad", new { disponible = true })
        );
        _api.Autenticar(Jefe());
        var regla = await LeerAsync(await EnviarAsync(HttpMethod.Post, Reglas, Regla()));
        var vigente = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Reglas}/vigente"));
        var lista = await LeerAsync(await EnviarAsync(HttpMethod.Get, "/v1/colaboradores?rol=ASESOR"));

        var lead = Sembrar(asesor);
        var todas = await LeerAsync(await EnviarAsync(HttpMethod.Get, "/v1/asignaciones?estado=ASIGNADO"));
        _api.Autenticar(tokenAsesor);
        var aceptada = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"/v1/asignaciones/{lead}/aceptacion"));
        var suyas = await LeerAsync(await EnviarAsync(HttpMethod.Get, "/v1/asignaciones"));
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: "sin-guid"));
        var ninguna = await LeerAsync(await EnviarAsync(HttpMethod.Get, "/v1/asignaciones"));
        var ajena = await EnviarAsync(HttpMethod.Post, $"/v1/asignaciones/{lead}/aceptacion");
        _api.Autenticar(Jefe());
        var sinOtro = await EnviarAsync(
            HttpMethod.Post,
            $"/v1/asignaciones/{lead}/reasignacion",
            new { idAsesorActual = asesor }
        );

        perfil
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo("idColaborador", "nombre", "rol", "agencia", "lineas", "disponible", "cargaActual");
        disponible.GetProperty("disponible").GetBoolean().Should().BeTrue();
        vigente.GetRawText().Should().Be(regla.GetRawText());
        lista.EnumerateArray().Single().GetProperty("rol").GetString().Should().Be("ASESOR");
        todas
            .EnumerateArray()
            .Single()
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo(
                "idLead",
                "linea",
                "agencia",
                "estado",
                "idAsesor",
                "fechaAsignacion",
                "venceEn",
                "creadaEn"
            );
        aceptada.GetProperty("estado").GetString().Should().Be("EN_GESTION");
        suyas.GetArrayLength().Should().Be(1);
        ninguna.GetArrayLength().Should().Be(0);
        await ajena.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS12.ASIGNACION_NO_ENCONTRADA", Cancelacion);
        await sinOtro.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS12.SIN_CANDIDATO", Cancelacion);
    }

    [Theory]
    [InlineData("/v1/asignaciones?estado=OTRO", RolColaborador.JefeComercial)]
    [InlineData("/v1/colaboradores?rol=OTRO", RolColaborador.Administrador)]
    public async Task Un_filtro_que_no_existe_es_400(string ruta, RolColaborador rol)
    {
        _api.Autenticar(TokensPrueba.Para(rol, Audiencia));

        await (await EnviarAsync(HttpMethod.Get, ruta)).DebeSerProblemaAsync(
            HttpStatusCode.BadRequest,
            "MS12.VALIDACION",
            Cancelacion
        );
    }

    [Theory]
    [InlineData("PUT", "/v1/colaboradores/11111111-1111-1111-1111-111111111111", "{}")]
    [InlineData("PUT", "/v1/colaboradores/11111111-1111-1111-1111-111111111111", "{\"rol\":\"REY\"}")]
    [InlineData("POST", Reglas, "{}")]
    [InlineData("POST", Reglas, "{mal")]
    [InlineData("PUT", "/v1/asesores/yo/disponibilidad", "{}")]
    [InlineData("POST", Lead + "/reasignacion", "null")]
    public async Task Un_cuerpo_no_valido_es_400_Problema(string metodo, string ruta, string cuerpo)
    {
        var rol = RolColaborador.JefeComercial;
        if (ruta.Contains("colaboradores", StringComparison.Ordinal))
        {
            rol = RolColaborador.Administrador;
        }
        else if (ruta.Contains("asesores", StringComparison.Ordinal))
        {
            rol = RolColaborador.Asesor;
        }

        _api.Autenticar(TokensPrueba.Para(rol, Audiencia));
        using var peticion = new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };

        var respuesta = await _api.Cliente.SendAsync(peticion, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS12.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("PUT", "/v1/colaboradores/11111111-1111-1111-1111-111111111111", RolColaborador.JefeComercial)]
    [InlineData("GET", "/v1/colaboradores", RolColaborador.Asesor)]
    [InlineData("PUT", "/v1/asesores/yo/disponibilidad", RolColaborador.JefeComercial)]
    [InlineData("POST", Reglas, RolColaborador.Administrador)]
    [InlineData("GET", Reglas + "/vigente", RolColaborador.Asesor)]
    [InlineData("GET", "/v1/asignaciones", RolColaborador.Administrador)]
    [InlineData("POST", Lead + "/aceptacion", RolColaborador.JefeComercial)]
    [InlineData("POST", Lead + "/reasignacion", RolColaborador.Asesor)]
    public async Task Sin_token_es_401_y_otro_servicio_o_rol_es_403(string metodo, string ruta, RolColaborador ajeno)
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(ajeno, "otra"), HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms02-conversacion", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.Para(ajeno, Audiencia), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(new HttpMethod(metodo), ruta, metodo == "GET" ? null : Regla()))
                .StatusCode.Should()
                .Be(esperado);
        }
    }

    [Fact]
    public async Task La_lectura_por_lote_trae_solo_los_leads_pedidos_y_al_asesor_solo_los_suyos()
    {
        var (asesor, otro) = (Guid.NewGuid(), Guid.NewGuid());
        _api.Autenticar(Jefe());
        await LeerAsync(await EnviarAsync(HttpMethod.Post, Reglas, Regla()));
        var (suyo, ajeno) = (Sembrar(asesor), Sembrar(otro));
        Sembrar(asesor);
        var ruta = $"/v1/asignaciones?lead={suyo}&lead={ajeno}&lead={Guid.NewGuid()}";

        _api.Autenticar(Jefe());
        var delJefe = await LeerAsync(await EnviarAsync(HttpMethod.Get, ruta));
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString()));
        var delAsesor = await LeerAsync(await EnviarAsync(HttpMethod.Get, ruta));
        var mala = await EnviarAsync(HttpMethod.Get, "/v1/asignaciones?lead=x");
        var demasiados = string.Join('&', Enumerable.Range(0, 101).Select(_ => $"lead={Guid.NewGuid()}"));
        var larga = await EnviarAsync(HttpMethod.Get, $"/v1/asignaciones?{demasiados}");

        delJefe.EnumerateArray().Select(a => a.GetProperty("idLead").GetGuid()).Should().BeEquivalentTo([suyo, ajeno]);
        delAsesor.EnumerateArray().Select(a => a.GetProperty("idLead").GetGuid()).Should().Equal(suyo);
        await mala.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS12.VALIDACION", Cancelacion);
        await larga.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS12.VALIDACION", Cancelacion);
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static string Jefe() => TokensPrueba.Para(RolColaborador.JefeComercial, Audiencia);

    private static object Regla() => new { idRegla = Guid.NewGuid(), parametros = Datos.Parametros() };

    private static object Perfil() =>
        new
        {
            nombre = Datos.Nombre,
            rol = "ASESOR",
            agencia = Datos.Agencia,
            correo = Datos.Correo,
            lineas = new[] { Datos.Linea },
        };

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private Guid Sembrar(Guid asesor)
    {
        var ahora = DateTimeOffset.UtcNow;
        var asignacion = Models.Asignacion.Nueva(Guid.NewGuid(), ahora);
        asignacion.Activar(Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, EstadoLead.Precalificado, ahora, TimeSpan.Zero);
        asignacion.Asignar(_e.Reglas.Single(), asesor, ahora);
        _e.Filas.Add(asignacion);
        return asignacion.IdLead;
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        _api.EnviarAsync(metodo, ruta, cuerpo, Cancelacion);
}
