using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Solicitudes;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Features.ElegirSimulacion.V1;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.TestShared;

namespace July.Services.Solicitudes.UnitTests;

/// <summary>CU-08 flujo 2, pasos 50 y 51.</summary>
public class ElegirSimulacionTests
{
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly SimulacionesFalso _simulaciones = new();
    private readonly RepositorioEnMemoria _repositorio;

    public ElegirSimulacionTests() => _repositorio = new(_publicador);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private ElegirSimulacionManejador Elegir => new(_repositorio, _simulaciones, _publicador, TimeProvider.System);

    [Fact]
    public async Task Elige_una_vez_cambia_de_eleccion_y_publica_cada_cambio()
    {
        var solicitud = await ConfirmadaAsync();
        var (primera, segunda) = (Simulada(solicitud), Simulada(solicitud));

        var elegida = await Elegir.HandleAsync(new(solicitud.IdSolicitud, primera), Cancelacion);
        await Elegir.HandleAsync(new(solicitud.IdSolicitud, primera), Cancelacion);
        var cambiada = await Elegir.HandleAsync(new(solicitud.IdSolicitud, segunda), Cancelacion);

        elegida.Valor.IdSimulacionElegida.Should().Be(primera);
        cambiada.Valor.IdSimulacionElegida.Should().Be(segunda);
        _simulaciones.Llamadas.Should().Be(2);
        _publicador
            .Eventos.Should()
            .Equal([primera, segunda], (e, id) =>
                e is EscenarioElegido x
                && (x.IdSolicitud, x.IdLead, x.IdSimulacion) == (solicitud.IdSolicitud, solicitud.IdLead, id)
                && x.ClaveEnrutamiento == "ms06.escenario-elegido"
            );
    }

    [Theory]
    [InlineData("no existe")]
    [InlineData("otra solicitud")]
    [InlineData("otra linea")]
    public async Task Una_simulacion_ajena_es_conflicto(string caso)
    {
        var solicitud = await ConfirmadaAsync();
        var id = Guid.NewGuid();
        if (caso != "no existe")
        {
            _simulaciones.Filas[id] =
                caso == "otra linea" ? new(solicitud.IdSolicitud, "VIVIENDA") : new(Guid.NewGuid(), "MICRO");
        }

        var resultado = await Elegir.HandleAsync(new(solicitud.IdSolicitud, id), Cancelacion);

        resultado.Error.Codigo.Should().Be("MS06.SIMULACION_NO_VALIDA");
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_solicitud_sin_confirmar_tras_choques_o_con_MS07_caido_no_elige()
    {
        var abierta = Datos.Solicitud();
        _repositorio.Sembrar(abierta);
        var confirmada = await ConfirmadaAsync();
        var id = Simulada(confirmada);

        (await Elegir.HandleAsync(new(Guid.NewGuid(), id), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS06.SOLICITUD_NO_ENCONTRADA");
        (await Elegir.HandleAsync(new(abierta.IdSolicitud, id), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS06.SOLICITUD_SIN_CONFIRMAR");
        for (var i = 0; i < 3; i++)
        {
            _repositorio.Choques.Enqueue(() => { });
        }

        (await Elegir.HandleAsync(new(confirmada.IdSolicitud, id), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS06.SOLICITUD_CAMBIO");
        _simulaciones.Caido = true;
        var elegir = () => Elegir.HandleAsync(new(confirmada.IdSolicitud, id), Cancelacion);
        await elegir.Should().ThrowAsync<DependenciaNoDisponibleException>();
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Elegir_exige_confirmada_y_cambiar_de_linea_borra_la_elegida()
    {
        var id = Guid.NewGuid();
        var abierta = await Datos.CompletaAsync();
        var sinConfirmar = () => abierta.Elegir(id, DateTimeOffset.UtcNow);
        sinConfirmar.Should().Throw<InvalidOperationException>();
        abierta.ActualizarEstado(EstadoSolicitud.Confirmada);
        abierta.Elegir(id, DateTimeOffset.UtcNow);

        abierta.CambiarLinea("MICRO", montoVale: true, plazoVale: true);
        abierta.IdSimulacionElegida.Should().Be(id);
        abierta.CambiarLinea("VIVIENDA", montoVale: false, plazoVale: false);
        abierta.IdSimulacionElegida.Should().BeNull();
    }

    [Fact]
    public void El_validador_de_la_eleccion()
    {
        var validador = new ElegirSimulacionValidador();

        validador.Validate(new ElegirSimulacionPeticion(Guid.NewGuid())).IsValid.Should().BeTrue();
        validador.Validate(new ElegirSimulacionPeticion(null)).IsValid.Should().BeFalse();
        validador.Validate(new ElegirSimulacionPeticion(Guid.Empty)).IsValid.Should().BeFalse();
    }

    private async Task<SolicitudCredito> ConfirmadaAsync()
    {
        var solicitud = await Datos.CompletaAsync();
        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
        _repositorio.Sembrar(solicitud);
        return solicitud;
    }

    private Guid Simulada(SolicitudCredito solicitud)
    {
        var id = Guid.NewGuid();
        _simulaciones.Filas[id] = new(solicitud.IdSolicitud, "MICRO");
        return id;
    }
}
