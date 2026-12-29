using System.Net;
using July.Panel.Bff.Clients;

namespace July.Panel.Bff.UnitTests;

public sealed class ServiciosTests
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reenvia_el_JWT_del_colaborador_y_conserva_estado_y_cuerpo()
    {
        var doble = new Doble(HttpStatusCode.NotFound, """{"codigo":"MS05.NO_ENCONTRADO"}""");

        var r = await new Servicios(doble).LeerAsync("ms05-leads", "/v1/leads", "Bearer abc", Cancelacion);

        doble.Autorizacion.Should().Be("Bearer abc");
        (r.Estado, r.Ok, r.Caido).Should().Be((404, false, false));
        ((string?)r.Cuerpo!["codigo"]).Should().Be("MS05.NO_ENCONTRADO");
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "no es json", 0)]
    [InlineData(HttpStatusCode.InternalServerError, "", 500)]
    public async Task Un_cuerpo_ilegible_o_un_500_cuenta_como_caido(HttpStatusCode estado, string cuerpo, int esperado)
    {
        var r = await new Servicios(new Doble(estado, cuerpo)).LeerAsync("ms05-leads", "/v1/leads", null, Cancelacion);

        (r.Estado, r.Caido).Should().Be((esperado, true));
    }

    [Fact]
    public async Task Sin_red_no_lanza()
    {
        var r = await new Servicios(new Doble(null, string.Empty)).LeerAsync("ms05-leads", "/v1/x", null, Cancelacion);

        (r.Estado, r.Caido, r.Cuerpo).Should().Be((0, true, null));
    }

    private sealed class Doble(HttpStatusCode? estado, string cuerpo) : HttpMessageHandler, IHttpClientFactory
    {
        public string? Autorizacion { get; private set; }

        public HttpClient CreateClient(string name) =>
            new(this, disposeHandler: false) { BaseAddress = new Uri("http://servicio") };

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Autorizacion = request.Headers.Authorization?.ToString();
            return estado is { } codigo
                ? Task.FromResult(new HttpResponseMessage(codigo) { Content = new StringContent(cuerpo) })
                : throw new HttpRequestException("sin red");
        }
    }
}
