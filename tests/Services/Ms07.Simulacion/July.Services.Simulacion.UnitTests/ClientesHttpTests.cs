using System.Globalization;
using System.Net;
using System.Text;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Shared.Clients;

namespace July.Services.Simulaciones.UnitTests;

public class ClientesHttpTests
{
    private const string Linea =
        """{"codigo":"MICRO","version":"v1","tasa":0.16,"plazos":[12],"montoMinimo":500,"montoMaximo":900}""";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lee_la_linea_y_las_condiciones()
    {
        var rutas = new List<string>();
        using var porLinea = Cliente(HttpStatusCode.OK, Linea, rutas);
        using var porCondiciones = Cliente(HttpStatusCode.OK, $$"""{"motivo":"m","linea":{{Linea}}}""", rutas);
        var cultura = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("es-EC"); // La coma decimal no llega a la URL.
        try
        {
            var linea = await new CatalogoLineasHttp(porLinea).ObtenerAsync("MICRO", Cancelacion);
            var condiciones = await new CatalogoLineasHttp(porCondiciones).CondicionesAsync(
                "MICRO",
                600.50m,
                12,
                Cancelacion
            );

            (linea!.Version, linea.Tasa, linea.MontoMaximo).Should().Be(("v1", 0.16m, 900m));
            (condiciones!.Motivo, condiciones.Linea.Codigo).Should().Be(("m", "MICRO"));
        }
        finally
        {
            CultureInfo.CurrentCulture = cultura;
        }

        rutas.Should().Equal("/v1/lineas-credito/MICRO", "/v1/lineas-credito/MICRO/condiciones?monto=600.50&plazo=12");
    }

    [Fact]
    public async Task Un_404_es_que_no_esta_vigente()
    {
        using var http = Cliente(HttpStatusCode.NotFound, "{}");

        (await new CatalogoLineasHttp(http).ObtenerAsync("X", Cancelacion)).Should().BeNull();
        (await new CatalogoLineasHttp(http).CondicionesAsync("X", 1, 1, Cancelacion)).Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]
    [InlineData(HttpStatusCode.OK, "null")]
    [InlineData(HttpStatusCode.OK, "<html>")]
    public async Task Cualquier_otro_fallo_es_no_disponible(HttpStatusCode estado, string cuerpo)
    {
        using var http = Cliente(estado, cuerpo);

        var leer = () => new CatalogoLineasHttp(http).ObtenerAsync("MICRO", Cancelacion);

        (await leer.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Error.Codigo.Should()
            .Be("MS07.CATALOGO_NO_DISPONIBLE");
    }

    private static HttpClient Cliente(HttpStatusCode estado, string cuerpo, List<string>? rutas = null) =>
        new(new Respuesta(estado, cuerpo, rutas)) { BaseAddress = new Uri("http://ms08.prueba") };

    private sealed class Respuesta(HttpStatusCode estado, string cuerpo, List<string>? rutas) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            rutas?.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(
                new HttpResponseMessage(estado)
                {
                    Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
                }
            );
        }
    }
}
