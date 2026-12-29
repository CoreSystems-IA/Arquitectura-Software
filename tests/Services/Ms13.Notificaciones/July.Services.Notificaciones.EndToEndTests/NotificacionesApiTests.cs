using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Models;
using July.Services.Notificaciones.Shared.Extensions;
using July.Services.Notificaciones.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Notificaciones.EndToEndTests;

/// <summary>La API de MS-13 en memoria, con dobles de Oracle.</summary>
public sealed class NotificacionesApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms13-notificaciones";
    private const string Avisos = "/v1/avisos";

    private readonly AvisosEnMemoria _avisos = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddNotificacionesCasosDeUso();
                builder.Services.AddSingleton<IAvisoRepositorio>(_avisos);
                builder.Services.AddSingleton<IEventPublisher>(_avisos);
            },
            app =>
            {
                app.MapNotificacionesEndpoints();
                app.MapDefaultEndpoints();
            }
        );
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Theory]
    [InlineData("GET", Avisos)]
    [InlineData("POST", Avisos + "/11111111-1111-1111-1111-111111111111/lectura")]
    public async Task Sin_token_es_401_y_un_servicio_403(string metodo, string ruta)
    {
        foreach (
            var (token, esperado) in new[]
            {
                (null, HttpStatusCode.Unauthorized),
                (TokensPrueba.Para(RolColaborador.Asesor, "otra"), HttpStatusCode.Unauthorized),
                (TokensPrueba.ParaServicio("ms12-asignacion", Audiencia), HttpStatusCode.Forbidden),
            }
        )
        {
            _api.Autenticar(token);
            (await EnviarAsync(new HttpMethod(metodo), ruta)).StatusCode.Should().Be(esperado);
        }
    }

    [Fact]
    public async Task Cada_token_lista_solo_lo_suyo()
    {
        var personal = Sembrar(Datos.Aviso(null, Datos.Asesor));
        var deAsesores = Sembrar(Datos.Aviso(en: Datos.Ahora.AddMinutes(1)));
        var todasLasAgencias = Sembrar(Datos.Aviso(RolColaborador.Agencia, en: Datos.Ahora.AddMinutes(2)));
        var deLoja = Sembrar(Datos.Aviso(RolColaborador.Agencia, agencia: "LOJA", en: Datos.Ahora.AddMinutes(3)));
        Sembrar(Datos.Aviso(RolColaborador.Agencia, agencia: "CATAMAYO"));
        Sembrar(Datos.Aviso(null, Guid.NewGuid()));

        (await ListarAsync(Token(RolColaborador.Asesor, sujeto: Datos.Asesor))).Should().Equal(deAsesores, personal);
        (await ListarAsync(Token(RolColaborador.Agencia, "LOJA"))).Should().Equal(deLoja, todasLasAgencias);
        (await ListarAsync(Token(RolColaborador.Agencia))).Should().Equal(todasLasAgencias);
        (await ListarAsync(Token(RolColaborador.Marketing))).Should().BeEmpty();
        (await ListarAsync(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: "sin-guid"))).Should().BeEmpty();
    }

    [Fact]
    public async Task Leer_marca_una_vez_un_ajeno_es_404_y_los_filtros_cumplen()
    {
        var viejo = Sembrar(Datos.Aviso());
        var nuevo = Sembrar(Datos.Aviso(en: Datos.Ahora.AddMinutes(1)));
        var token = Token(RolColaborador.Asesor);
        _api.Autenticar(token);

        var primera = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{Avisos}/{nuevo}/lectura"));
        var repetida = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{Avisos}/{nuevo}/lectura"));

        repetida.GetRawText().Should().Be(primera.GetRawText());
        primera
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo(
                "idAviso",
                "rolDestino",
                "idColaboradorDestino",
                "agencia",
                "contenido",
                "estado",
                "creadoEn",
                "leidoEn"
            );
        (primera.GetProperty("estado").GetString(), primera.GetProperty("rolDestino").GetString())
            .Should()
            .Be(("PENDIENTE", "ASESOR"));
        (await ListarAsync(token, "?soloNoLeidos=true")).Should().Equal(viejo);
        var antesDe = Uri.EscapeDataString(Datos.Ahora.AddMinutes(1).ToString("O"));
        (await ListarAsync(token, $"?antesDe={antesDe}")).Should().Equal(viejo);

        _api.Autenticar(Token(RolColaborador.Marketing));
        await (await EnviarAsync(HttpMethod.Post, $"{Avisos}/{nuevo}/lectura")).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS13.AVISO_NO_ENCONTRADO",
            Cancelacion
        );
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato()
    {
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));
    }

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private static string Token(RolColaborador rol, string? agencia = null, Guid? sujeto = null) =>
        TokensPrueba.Para(rol, Audiencia, agencia, (sujeto ?? Guid.NewGuid()).ToString());

    private Guid Sembrar(Aviso aviso)
    {
        _avisos.Agregar(aviso);
        return aviso.Id;
    }

    private async Task<IEnumerable<Guid>> ListarAsync(string token, string consulta = "")
    {
        _api.Autenticar(token);
        var lista = await LeerAsync(await EnviarAsync(HttpMethod.Get, Avisos + consulta));
        return lista.EnumerateArray().Select(a => a.GetProperty("idAviso").GetGuid()).ToList();
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta) =>
        _api.EnviarAsync(metodo, ruta, null, Cancelacion);
}
