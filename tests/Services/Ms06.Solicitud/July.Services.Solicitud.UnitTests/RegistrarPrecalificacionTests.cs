using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Precalificacion;
using July.Services.Solicitudes.Features.RegistrarPrecalificacion.V1;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.TestShared;
using Microsoft.Extensions.Logging.Abstractions;

namespace July.Services.Solicitudes.UnitTests;

/// <summary>CU-08 flujo 2, paso 68: MS-06 guarda lo que decidió MS-09.</summary>
public class RegistrarPrecalificacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Guarda_el_resultado_y_sustituye_los_factores()
    {
        var (solicitud, simulacion) = await ElegidaAsync();

        solicitud
            .RegistrarPrecalificacion(Emitida(solicitud, simulacion, Ahora, ResultadoPrecalificacion.ARevisar, "REV-1"))
            .Should()
            .BeTrue();
        solicitud.Resultado.Should().Be(ResultadoPrecalificacion.ARevisar);
        solicitud.NumeroCasoRevision.Should().Be("REV-1");
        solicitud.RegistrarPrecalificacion(Emitida(solicitud, simulacion, Ahora.AddSeconds(1))).Should().BeTrue();

        (solicitud.Resultado, solicitud.CapacidadPago, solicitud.VersionReglas, solicitud.PrecalificadoEn)
            .Should()
            .Be((ResultadoPrecalificacion.Apto, 210m, "v1", Ahora.AddSeconds(1)));
        solicitud.ResultadoCondicionado.Should().BeTrue();
        solicitud.NumeroCasoRevision.Should().BeNull();
        solicitud.Factores.Should().Equal("uno", "dos");
        solicitud.IdReglaPrecalificacion.Should().NotBeNull();
    }

    [Theory]
    [InlineData("otra simulacion")]
    [InlineData("repetido")]
    [InlineData("anterior")]
    [InlineData("sin campos")]
    public async Task Ignora_lo_que_no_es_de_la_elegida_o_no_es_posterior(string caso)
    {
        var (solicitud, simulacion) = await ElegidaAsync();
        solicitud.RegistrarPrecalificacion(Emitida(solicitud, simulacion, Ahora)).Should().BeTrue();
        var evento = caso switch
        {
            "otra simulacion" => Emitida(solicitud, Guid.NewGuid(), Ahora.AddDays(1)),
            "repetido" => Emitida(solicitud, simulacion, Ahora),
            "anterior" => Emitida(solicitud, simulacion, Ahora.AddSeconds(-1)),
            _ => new PrecalificacionEmitida(
                solicitud.IdLead,
                solicitud.IdSolicitud,
                ResultadoPrecalificacion.NoApto,
                "v2"
            ),
        };

        solicitud.RegistrarPrecalificacion(evento).Should().BeFalse();

        (solicitud.VersionReglas, solicitud.PrecalificadoEn).Should().Be(("v1", Ahora));
    }

    [Theory]
    [InlineData("otra simulacion")]
    [InlineData("otra linea")]
    public async Task Cambiar_de_escenario_o_de_linea_borra_el_resultado(string caso)
    {
        var (solicitud, simulacion) = await ElegidaAsync();
        solicitud.RegistrarPrecalificacion(Emitida(solicitud, simulacion, Ahora));

        // Volver a elegir la misma o la misma línea no lo toca.
        solicitud.Elegir(simulacion, Ahora.AddDays(1));
        solicitud.CambiarLinea("MICRO", montoVale: true, plazoVale: true);
        solicitud.Resultado.Should().NotBeNull();
        solicitud.SimulacionElegidaEn.Should().Be(Ahora);

        if (caso == "otra linea")
        {
            solicitud.CambiarLinea("VIVIENDA", montoVale: false, plazoVale: false);
        }
        else
        {
            solicitud.Elegir(Guid.NewGuid(), Ahora.AddDays(1));
        }

        solicitud.Resultado.Should().BeNull();
        solicitud.CapacidadPago.Should().BeNull();
        solicitud.PrecalificadoEn.Should().BeNull();
        solicitud.VersionReglas.Should().BeNull();
        solicitud.IdReglaPrecalificacion.Should().BeNull();
        solicitud.ResultadoCondicionado.Should().BeFalse();
        solicitud.Factores.Should().BeEmpty();
    }

    [Fact]
    public async Task El_manejador_guarda_ignora_o_falla_sin_solicitud()
    {
        var repositorio = new RepositorioEnMemoria(new PublicadorEnMemoria());
        var (solicitud, simulacion) = await ElegidaAsync();
        repositorio.Sembrar(solicitud);
        var manejador = new RegistrarPrecalificacionManejador(
            repositorio,
            NullLogger<RegistrarPrecalificacionManejador>.Instance
        );

        var guardada = await manejador.HandleAsync(new(Emitida(solicitud, simulacion, Ahora)), Cancelacion);
        await repositorio.GuardarAsync(Cancelacion);
        var ignorada = await manejador.HandleAsync(new(Emitida(solicitud, Guid.NewGuid(), Ahora)), Cancelacion);
        var desconocida = await manejador.HandleAsync(new(Emitida(Datos.Solicitud(), simulacion, Ahora)), Cancelacion);

        guardada.Valor.Should().BeTrue();
        ignorada.Valor.Should().BeFalse();
        desconocida.Error.Codigo.Should().Be("MS06.SOLICITUD_NO_ENCONTRADA");
        repositorio.Filas[solicitud.IdSolicitud].Resultado.Should().Be(ResultadoPrecalificacion.Apto);
    }

    private static async Task<(SolicitudCredito Solicitud, Guid Simulacion)> ElegidaAsync()
    {
        var solicitud = await Datos.CompletaAsync();
        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
        var simulacion = Guid.NewGuid();
        solicitud.Elegir(simulacion, Ahora);
        return (solicitud, simulacion);
    }

    private static PrecalificacionEmitida Emitida(
        SolicitudCredito s,
        Guid simulacion,
        DateTimeOffset cuando,
        ResultadoPrecalificacion resultado = ResultadoPrecalificacion.Apto,
        string? caso = null
    ) =>
        new(s.IdLead, s.IdSolicitud, resultado, "v1")
        {
            OcurridoEn = cuando,
            IdSimulacion = simulacion,
            IdRegla = Guid.NewGuid(),
            CapacidadPago = 210m,
            ResultadoCondicionado = true,
            Factores = ["uno", "dos"],
            NumeroCasoRevision = caso,
        };
}
