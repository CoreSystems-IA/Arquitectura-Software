using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Shared.Extensions;
using July.Services.Auditoria.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Auditoria.EndToEndTests;

/// <summary>La API de MS-14 con un doble en su puerto.</summary>
public sealed class AuditoriaApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms14-auditoria";

    private static readonly Guid Lead = new("77777777-7777-7777-7777-777777777777");

    private readonly BitacoraEnMemoria _bitacora = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _bitacora.Anotar([.. Datos.Muestras(Lead)]);
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddAuditoriaCasosDeUso();
                builder.Services.AddSingleton<IBitacoraRepositorio>(_bitacora);
            },
            app =>
            {
                app.MapAuditoriaEndpoints();
                app.MapDefaultEndpoints();
            }
        );
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task C2_y_C3_el_delegado_consulta_verifica_y_reconstruye()
    {
        Como(RolColaborador.ProteccionDatos);

        var pagina = await LeerAsync("/v1/bitacora?entidad=Lead&id=" + Lead);
        var fila = pagina.GetProperty("eventos")[0];
        fila.GetProperty("agente").GetString().Should().Be("JULY");
        fila.GetProperty("hash").GetString().Should().HaveLength(64);
        (await LeerAsync("/v1/bitacora?desde=2000-01-01&hasta=2001-01-01Z&despuesDe=3"))
            .GetProperty("eventos")
            .GetArrayLength()
            .Should()
            .Be(0);
        (await LeerAsync("/v1/bitacora/verificacion")).GetProperty("integra").GetBoolean().Should().BeTrue();
        (await LeerAsync($"/v1/leads/{Lead}/recorrido")).GetArrayLength().Should().BePositive();
        (await LeerAsync("/v1/embudo")).GetProperty("conCita").GetInt32().Should().Be(1);
    }

    [Theory]
    [InlineData("/v1/bitacora?id=no")]
    [InlineData("/v1/bitacora?desde=ayer")]
    [InlineData("/v1/bitacora?despuesDe=-1")]
    [InlineData("/v1/bitacora?despuesDe=x")]
    [InlineData("/v1/embudo?desde=2027-02-01&hasta=2027-01-01")]
    public async Task Un_parametro_no_valido_es_400(string ruta)
    {
        Como(RolColaborador.ProteccionDatos);

        var respuesta = await PedirAsync(ruta);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS14.VALIDACION", Cancelacion);
    }

    [Fact]
    public async Task Un_lead_sin_nada_anotado_es_404()
    {
        Como(RolColaborador.JefeComercial);

        var respuesta = await PedirAsync($"/v1/leads/{Guid.NewGuid()}/recorrido");

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS14.RECORRIDO_NO_ENCONTRADO", Cancelacion);
    }

    [Theory]
    [InlineData("/v1/bitacora", RolColaborador.ProteccionDatos)]
    [InlineData("/v1/bitacora/verificacion", RolColaborador.ProteccionDatos)]
    [InlineData(
        "/v1/leads/77777777-7777-7777-7777-777777777777/recorrido",
        RolColaborador.ProteccionDatos,
        RolColaborador.JefeComercial
    )]
    [InlineData("/v1/embudo", RolColaborador.ProteccionDatos, RolColaborador.JefeComercial, RolColaborador.Marketing)]
    public async Task Sin_token_es_401_y_con_otro_rol_403(string ruta, params RolColaborador[] permitidos)
    {
        _api.Autenticar(null);
        (await PedirAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        foreach (var rol in Enum.GetValues<RolColaborador>())
        {
            Como(rol);
            (await PedirAsync(ruta))
                .StatusCode.Should()
                .Be(permitidos.Contains(rol) ? HttpStatusCode.OK : HttpStatusCode.Forbidden, rol.ToString());
        }

        _api.Autenticar(TokensPrueba.ParaServicio("ms02-conversacion", Audiencia));
        (await PedirAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private void Como(RolColaborador rol) => _api.Autenticar(TokensPrueba.Para(rol, Audiencia));

    private Task<HttpResponseMessage> PedirAsync(string ruta) =>
        _api.EnviarAsync(HttpMethod.Get, ruta, null, Cancelacion);

    private async Task<JsonElement> LeerAsync(string ruta)
    {
        var respuesta = await PedirAsync(ruta);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }
}
