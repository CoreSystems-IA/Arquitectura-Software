using System.Net;
using System.Text;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Shared.Clients;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Precalificaciones.UnitTests;

public class ClientesHttpTests
{
    private static readonly Guid Id = new("11111111-1111-1111-1111-111111111111");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lee_solo_lo_que_usa_de_cada_servicio()
    {
        using var solicitudes = Cliente(
            HttpStatusCode.OK,
            $$"""
            {"idSolicitud":"{{Id}}","idLead":"{{Id}}","idProspecto":"{{Id}}","linea":"MICRO","estado":"CONFIRMADA",
             "ingresosMensuales":1400,"idSimulacionElegida":null,"simulacionElegidaEn":null,"destino":"x"}
            """
        );
        using var simulaciones = Cliente(
            HttpStatusCode.OK,
            $$"""{"idSolicitud":"{{Id}}","linea":"MICRO","cuotaMensual":180.5}"""
        );
        using var prospectos = Cliente(
            HttpStatusCode.OK,
            """{"edad":null,"condicionSocio":"NO_SOCIO","cedula":"0100000009"}"""
        );

        (await new SolicitudesHttp(solicitudes).ObtenerAsync(Id, Cancelacion))
            .Should()
            .Be(new SolicitudLeida(Id, Id, "MICRO", EstadoSolicitud.Confirmada, 1400, null, null));
        (await new SimulacionesHttp(simulaciones).ObtenerAsync(Id, Cancelacion))
            .Should()
            .Be(new SimulacionLeida(Id, "MICRO", 180.5m));
        (await new ProspectosHttp(prospectos).ObtenerAsync(Id, Cancelacion))
            .Should()
            .Be(new ProspectoLeido(null, CondicionSocio.NoSocio));
    }

    [Fact]
    public async Task Un_404_es_nulo()
    {
        using var cliente = Cliente(HttpStatusCode.NotFound, string.Empty);

        (await new SolicitudesHttp(cliente).ObtenerAsync(Id, Cancelacion)).Should().BeNull();
        (await new SimulacionesHttp(cliente).ObtenerAsync(Id, Cancelacion)).Should().BeNull();
        (await new ProspectosHttp(cliente).ObtenerAsync(Id, Cancelacion)).Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.Unauthorized, "")]
    [InlineData(HttpStatusCode.OK, "null")]
    // Sin la cuota o sin la condición no se decide con un valor por defecto.
    [InlineData(HttpStatusCode.OK, "{}")]
    public async Task Cualquier_otro_fallo_es_no_disponible(HttpStatusCode estado, string cuerpo)
    {
        using var cliente = Cliente(estado, cuerpo);
        Func<Task>[] lecturas =
        [
            () => new SolicitudesHttp(cliente).ObtenerAsync(Id, Cancelacion),
            () => new SimulacionesHttp(cliente).ObtenerAsync(Id, Cancelacion),
            () => new ProspectosHttp(cliente).ObtenerAsync(Id, Cancelacion),
        ];

        foreach (var lectura in lecturas)
        {
            await lectura.Should().ThrowAsync<DependenciaNoDisponibleException>();
        }
    }

    private static HttpClient Cliente(HttpStatusCode estado, string cuerpo) =>
        new(new Fijo(estado, cuerpo)) { BaseAddress = new Uri("http://servicio.july.prueba") };

    private sealed class Fijo(HttpStatusCode estado, string cuerpo) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(estado)
                {
                    Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
                }
            );
    }
}
