using System.Net;
using System.Text;
using System.Text.Json;
using July.Services.Comprension.Features.DetectarIntencion.V1;
using July.Services.Comprension.Shared.Clients;
using July.Services.Comprension.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace July.Services.Comprension.UnitTests;

public class ClientesTests
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Necesito 5000 para mi negocio a 2 años", Intencion.Credito, "MICRO", 5000, 24)]
    [InlineData("quiero un préstamo de 800", Intencion.Desconocida, null, 800, null)]
    [InlineData("¿qué requisitos piden?", Intencion.PreguntaFrecuente, null, null, null)]
    [InlineData("quiero hablar con un asesor", Intencion.HablarConAsesor, null, null, null)]
    [InlineData("retiro mi consentimiento", Intencion.RetirarConsentimiento, null, null, null)]
    [InlineData("buenos días", Intencion.Desconocida, null, null, null)]
    public async Task El_modelo_simulado_hace_funcionar_el_flujo_local(
        string texto,
        Intencion intencion,
        string? linea,
        int? monto,
        int? plazo
    )
    {
        using var llm = new ClienteLlmSimulado();
        var manejador = new DetectarIntencionManejador(
            llm,
            new CatalogoEnMemoria(),
            new PublicadorEnMemoria(),
            Options.Create(new OpcionesComprension()),
            new RegistroEnMemoria<DetectarIntencionManejador>()
        );

        var resultado = (await manejador.HandleAsync(new(Guid.NewGuid(), texto), Cancelacion)).Valor;

        (resultado.Intencion, resultado.LineaCodigo, resultado.Monto, resultado.Plazo)
            .Should()
            .Be((intencion, linea, monto, plazo));
    }

    [Fact]
    public async Task El_modelo_simulado_atiende_la_cancelacion_y_no_transmite_por_partes()
    {
        using var llm = new ClienteLlmSimulado();

        var cancelado = () => llm.GetResponseAsync([], cancellationToken: new CancellationToken(canceled: true));
        var porPartes = () => llm.GetStreamingResponseAsync([], cancellationToken: Cancelacion);

        await cancelado.Should().ThrowAsync<OperationCanceledException>();
        porPartes.Should().Throw<NotSupportedException>();
        llm.GetService(typeof(IChatClient)).Should().BeNull();
    }

    [Fact]
    public async Task El_catalogo_lee_las_lineas_de_MS_08()
    {
        var (catalogo, pedidas) = Catalogo(
            HttpStatusCode.OK,
            """[{"codigo":"MICRO","nombre":"Microcrédito","palabrasClave":["negocio"]}]"""
        );

        var lineas = await catalogo.VigentesAsync(Cancelacion);

        lineas.Should().ContainSingle().Which.PalabrasClave.Should().Equal("negocio");
        pedidas.Should().Equal("/v1/lineas-credito");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "[]", typeof(HttpRequestException))]
    [InlineData(HttpStatusCode.Unauthorized, "", typeof(HttpRequestException))]
    [InlineData(HttpStatusCode.OK, "no es JSON", typeof(JsonException))]
    [InlineData(HttpStatusCode.OK, "null", typeof(InvalidOperationException))]
    public async Task Un_fallo_de_MS_08_es_una_excepcion(HttpStatusCode estado, string cuerpo, Type error)
    {
        var (catalogo, _) = Catalogo(estado, cuerpo);

        var leer = () => catalogo.VigentesAsync(Cancelacion);

        (await leer.Should().ThrowAsync<Exception>()).Which.Should().BeOfType(error);
    }

    private static (CatalogoLineasHttp Catalogo, List<string> Pedidas) Catalogo(HttpStatusCode estado, string cuerpo)
    {
        var pedidas = new List<string>();
        var manejador = new Respuesta(peticion =>
        {
            pedidas.Add(peticion.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(estado)
            {
                Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
            };
        });
        var cliente = new HttpClient(manejador) { BaseAddress = new Uri("http://ms08-catalogo") };
        return (new CatalogoLineasHttp(cliente), pedidas);
    }

    private sealed class Respuesta(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}
