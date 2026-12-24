using System.Globalization;
using System.Net;
using System.Text;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.Shared.Clients;

namespace July.Services.Solicitudes.UnitTests;

public class ClientesHttpTests
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lee_la_identidad_la_linea_y_las_condiciones()
    {
        var rutas = new List<string>();
        using var http = Cliente(
            HttpStatusCode.OK,
            """{"nombres":"Ana","nombre":"Micro","montoMinimo":500.50,"motivo":"m"}""",
            rutas
        );
        var id = Guid.NewGuid();
        var catalogo = new CatalogoLineasHttp(http);
        var cultura = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("es-EC"); // La coma decimal no llega a la URL.
        try
        {
            (await new ProspectosHttp(http).IdentidadAsync(id, Cancelacion))
                .Should()
                .Be(new IdentidadProspecto("Ana", null, null, null));
            (await catalogo.ObtenerAsync("MICRO", Cancelacion)).Should().Be(new LineaVigente("Micro", 500.50m));
            (await catalogo.CondicionesAsync("MICRO", 1000.50m, 12, Cancelacion)).Should().Be(new Condiciones("m"));
            await catalogo.CondicionesAsync("MICRO", 1000m, null, Cancelacion);
        }
        finally
        {
            CultureInfo.CurrentCulture = cultura;
        }

        rutas
            .Should()
            .Equal(
                $"/v1/prospectos/{id}",
                "/v1/lineas-credito/MICRO",
                "/v1/lineas-credito/MICRO/condiciones?monto=1000.50&plazo=12",
                "/v1/lineas-credito/MICRO/condiciones?monto=1000"
            );
    }

    [Fact]
    public async Task Lee_la_simulacion_de_MS07_o_nada()
    {
        var rutas = new List<string>();
        var solicitud = Guid.NewGuid();
        using var http = Cliente(HttpStatusCode.OK, $$"""{"idSolicitud":"{{solicitud}}","linea":"MICRO"}""", rutas);
        using var sin = Cliente(HttpStatusCode.NotFound, "{}");
        using var caido = Cliente(HttpStatusCode.InternalServerError, "{}");
        var id = Guid.NewGuid();

        (await new SimulacionesHttp(http).ObtenerAsync(id, Cancelacion))
            .Should()
            .Be(new SimulacionLeida(solicitud, "MICRO"));
        (await new SimulacionesHttp(sin).ObtenerAsync(id, Cancelacion)).Should().BeNull();
        var leer = () => new SimulacionesHttp(caido).ObtenerAsync(id, Cancelacion);
        (await leer.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Error.Codigo.Should()
            .Be("MS06.SIMULACIONES_NO_DISPONIBLE");
        rutas.Should().Equal($"/v1/simulaciones/{id}");
    }

    [Fact]
    public async Task Un_404_es_que_no_existe()
    {
        using var http = Cliente(HttpStatusCode.NotFound, "{}");
        var catalogo = new CatalogoLineasHttp(http);

        (await new ProspectosHttp(http).IdentidadAsync(Guid.NewGuid(), Cancelacion))
            .Should()
            .Be(IdentidadProspecto.Ninguna);
        (await catalogo.ObtenerAsync("X", Cancelacion)).Should().BeNull();
        (await catalogo.CondicionesAsync("X", 1, null, Cancelacion)).Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]
    [InlineData(HttpStatusCode.OK, "null")]
    [InlineData(HttpStatusCode.OK, "<html>")]
    public async Task Cualquier_otro_fallo_es_no_disponible(HttpStatusCode estado, string cuerpo)
    {
        using var http = Cliente(estado, cuerpo);

        var prospectos = () => new ProspectosHttp(http).IdentidadAsync(Guid.NewGuid(), Cancelacion);
        var catalogo = () => new CatalogoLineasHttp(http).ObtenerAsync("MICRO", Cancelacion);

        (await prospectos.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Error.Codigo.Should()
            .Be("MS06.PROSPECTOS_NO_DISPONIBLE");
        (await catalogo.Should().ThrowAsync<DependenciaNoDisponibleException>())
            .Which.Error.Codigo.Should()
            .Be("MS06.CATALOGO_NO_DISPONIBLE");
    }

    [Fact]
    public async Task Sin_red_o_sin_respuesta_a_tiempo_es_no_disponible()
    {
        using var sinRed = new HttpClient(new Manejador(_ => throw new HttpRequestException("sin red")))
        {
            BaseAddress = new Uri("http://prueba"),
        };
        using var lento = new HttpClient(new Manejador(async ct => await Task.Delay(Timeout.Infinite, ct)))
        {
            BaseAddress = new Uri("http://prueba"),
            Timeout = TimeSpan.FromMilliseconds(50),
        };

        foreach (var http in new[] { sinRed, lento })
        {
            var leer = () => new CatalogoLineasHttp(http).ObtenerAsync("MICRO", Cancelacion);
            await leer.Should().ThrowAsync<DependenciaNoDisponibleException>();
        }
    }

    [Fact]
    public async Task La_cancelacion_de_quien_llama_no_es_un_fallo_del_otro_servicio()
    {
        using var http = Cliente(HttpStatusCode.OK, "{}");
        using var cancelada = new CancellationTokenSource();
        await cancelada.CancelAsync();

        var leer = () => new CatalogoLineasHttp(http).ObtenerAsync("MICRO", cancelada.Token);

        await leer.Should().ThrowAsync<OperationCanceledException>();
    }

    private static HttpClient Cliente(HttpStatusCode estado, string cuerpo, List<string>? rutas = null) =>
        new(
            new Manejador(
                _ => Task.CompletedTask,
                peticion =>
                {
                    rutas?.Add(peticion.RequestUri!.PathAndQuery);
                    return new HttpResponseMessage(estado)
                    {
                        Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
                    };
                }
            )
        )
        {
            BaseAddress = new Uri("http://prueba"),
        };

    private sealed class Manejador(
        Func<CancellationToken, Task> antes,
        Func<HttpRequestMessage, HttpResponseMessage>? responder = null
    ) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            await antes(cancellationToken);
            return responder?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
