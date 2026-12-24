using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentValidation;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Seguridad;

namespace July.BuildingBlocks.UnitTests.Web;

public class ServiceDefaultsTests
{
    private const string Audiencia = "prueba";

    [Fact]
    public async Task Un_resultado_exitoso_es_200_con_el_valor()
    {
        await using var api = await IniciarAsync();

        var texto = await api.Cliente.GetStringAsync(Ruta("/ok"), TestContext.Current.CancellationToken);

        texto.Should().Be("7");
    }

    [Theory]
    [InlineData(TipoError.Validacion)]
    [InlineData(TipoError.NoAutorizado)]
    [InlineData(TipoError.Prohibido)]
    [InlineData(TipoError.NoEncontrado)]
    [InlineData(TipoError.Conflicto)]
    [InlineData(TipoError.Externo)]
    public async Task Un_fallo_es_problem_json_con_el_esquema_Problema(TipoError tipo)
    {
        await using var api = await IniciarAsync();

        var respuesta = await api.Cliente.GetAsync(Ruta($"/fallo/{(int)tipo}"), TestContext.Current.CancellationToken);
        var problema = await LeerAsync(respuesta);

        ((int)respuesta.StatusCode).Should().Be((int)tipo);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        problema.GetProperty("codigo").GetString().Should().Be("MS01.FALLO");
        problema.GetProperty("title").GetString().Should().Be("Falló.");
        problema.GetProperty("type").GetString().Should().EndWith("/errores/MS01.FALLO");
        problema.GetProperty("status").GetInt32().Should().Be((int)tipo);
    }

    [Theory]
    [InlineData("{\"nombre\":\"\"}")]
    [InlineData("{mal")]
    [InlineData("null")]
    [InlineData("")]
    public async Task Un_cuerpo_no_valido_o_mal_formado_es_400_con_el_codigo_del_servicio(string cuerpo)
    {
        await using var api = await IniciarAsync();
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        var respuesta = await api.Cliente.PostAsync(Ruta("/eco"), contenido, TestContext.Current.CancellationToken);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await LeerAsync(respuesta)).GetProperty("codigo").GetString().Should().Be("MS01.VALIDACION");
    }

    [Fact]
    public async Task El_400_de_validacion_dice_el_campo_sin_repetir_el_valor()
    {
        await using var api = await IniciarAsync();

        var respuesta = await api.Cliente.PostAsJsonAsync(
            "/eco",
            new Cuerpo("valor-demasiado-largo"),
            TestContext.Current.CancellationToken
        );
        var texto = await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        texto.Should().Contain("\"nombre\"").And.NotContain("valor-demasiado-largo");
    }

    [Fact]
    public async Task Un_500_no_muestra_detalles()
    {
        await using var api = await IniciarAsync();

        var respuesta = await api.Cliente.GetAsync(Ruta("/explota"), TestContext.Current.CancellationToken);
        var texto = await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        respuesta.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        texto.Should().NotContain("secreto").And.NotContain("InvalidOperationException");
    }

    [Theory]
    [InlineData("ms02", HttpStatusCode.OK)]
    [InlineData("ms09", HttpStatusCode.OK)]
    [InlineData("ms05", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task SoloServicios_exige_un_azp_de_la_lista(string? servicio, HttpStatusCode esperado)
    {
        await using var api = await IniciarAsync();
        api.Autenticar(servicio is null ? null : TokensPrueba.ParaServicio(servicio, Audiencia));

        var respuesta = await api.Cliente.GetAsync(Ruta("/interno"), TestContext.Current.CancellationToken);

        respuesta.StatusCode.Should().Be(esperado);
    }

    [Theory]
    [InlineData("ms02", null, HttpStatusCode.OK)]
    [InlineData("ms05", null, HttpStatusCode.Forbidden)]
    [InlineData(null, RolColaborador.ProductosCredito, HttpStatusCode.OK)]
    [InlineData(null, RolColaborador.Administrador, HttpStatusCode.Forbidden)]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    public async Task ServiciosORol_admite_el_servicio_o_el_rol(
        string? servicio,
        RolColaborador? rol,
        HttpStatusCode esperado
    )
    {
        await using var api = await IniciarAsync();
        var token = rol is { } r ? TokensPrueba.Para(r, Audiencia) : null;
        if (servicio is not null)
        {
            token = TokensPrueba.ParaServicio(servicio, Audiencia);
        }

        api.Autenticar(token);

        var respuesta = await api.Cliente.GetAsync(Ruta("/mixto"), TestContext.Current.CancellationToken);

        respuesta.StatusCode.Should().Be(esperado);
    }

    private static Uri Ruta(string ruta) => new(ruta, UriKind.Relative);

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta) =>
        await respuesta.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private static Task<ApiEnMemoria> IniciarAsync() =>
        ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddSingleton<IValidator<Cuerpo>, CuerpoValidador>();
            },
            app =>
            {
                app.MapGet("/ok", () => Result.Ok(7).AHttp());
                app.MapGet("/fallo/{tipo:int}", (int tipo) =>
                    Result.Falla<int>(new Error("MS01.FALLO", "Falló.", (TipoError)tipo)).AHttp()
                );
                app.MapPost("/eco", (Cuerpo cuerpo) => cuerpo).Validar<Cuerpo>("MS01");
                app.MapGet("/explota", IResult () => throw new InvalidOperationException("secreto"));
                app.MapGet("/interno", () => 1).RequireAuthorization(PoliticasJuly.SoloServicios("ms02", "ms09"));
                app.MapGet("/mixto", () => 1)
                    .RequireAuthorization(PoliticasJuly.ServiciosORol(["ms02"], RolesPanel.ProductosCredito));
                app.MapDefaultEndpoints();
            }
        );

    public sealed record Cuerpo(string Nombre);

    private sealed class CuerpoValidador : AbstractValidator<Cuerpo>
    {
        public CuerpoValidador() => RuleFor(c => c.Nombre).NotEmpty().MaximumLength(5).WithMessage("Nombre no válido.");
    }
}
