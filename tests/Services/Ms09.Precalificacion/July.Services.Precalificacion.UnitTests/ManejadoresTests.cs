using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Features.ConsultarRegla.V1;
using July.Services.Precalificaciones.Features.Precalificar.V1;
using July.Services.Precalificaciones.Features.PublicarRegla.V1;
using July.Services.Precalificaciones.TestShared;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Precalificacion;

namespace July.Services.Precalificaciones.UnitTests;

public class ManejadoresTests
{
    private readonly ReglasEnMemoria _reglas = new();
    private readonly OutboxEnMemoria _outbox = new();
    private FuentesFalsas _fuentes = FuentesFalsas.Confirmada();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private PrecalificarManejador Precalificar =>
        new(_reglas, _fuentes, _fuentes, _fuentes, _outbox, _outbox, TimeProvider.System);

    private PublicarReglaManejador Publicar => new(_reglas, TimeProvider.System);

    [Fact]
    public async Task C2_y_C4_devuelve_el_resultado_y_publica_un_solo_evento_aunque_se_repita()
    {
        _reglas.Filas.Add(Datos.Regla());

        var primera = await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);
        var repetida = await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        repetida.Valor.Should().BeEquivalentTo(primera.Valor);
        (primera.Valor.Resultado, primera.Valor.CapacidadPago, primera.Valor.VersionReglas)
            .Should()
            .Be((ResultadoPrecalificacion.Apto, 210m, "v1"));
        primera.Valor.NumeroCasoRevision.Should().BeNull();
        primera.Valor.Explicacion.Should().Contain("no vinculante");
        var evento = _outbox.Eventos.Should().ContainSingle().Which.Should().BeOfType<PrecalificacionEmitida>().Which;
        (evento.IdLead, evento.IdSolicitud, evento.IdSimulacion, evento.IdRegla)
            .Should()
            .Be((_fuentes.IdLead, _fuentes.IdSolicitud, _fuentes.IdSimulacion, _reglas.Filas[0].IdRegla));
        (evento.Resultado, evento.CapacidadPago, evento.ResultadoCondicionado, evento.VersionReglas)
            .Should()
            .Be((ResultadoPrecalificacion.Apto, 210m, false, "v1"));
        evento.Factores.Should().Equal(primera.Valor.Factores);
    }

    [Fact]
    public async Task C3_A_REVISAR_publica_el_resultado_el_caso_y_el_aviso_una_vez()
    {
        _reglas.Filas.Add(Datos.Regla());
        _fuentes = FuentesFalsas.Confirmada(cuota: 200);

        var primera = await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);
        var repetida = await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        var numero = primera.Valor.NumeroCasoRevision;
        numero.Should().StartWith("REV-").And.Be(repetida.Valor.NumeroCasoRevision);
        _outbox.Eventos.Should().HaveCount(3);
        _outbox.Eventos.OfType<PrecalificacionEmitida>().Single().NumeroCasoRevision.Should().Be(numero);
        var caso = _outbox.Eventos.OfType<CasoRevisionAbierto>().Single();
        (caso.IdSolicitud, caso.IdLead, caso.NumeroCaso, caso.ClaveEnrutamiento)
            .Should()
            .Be((_fuentes.IdSolicitud, _fuentes.IdLead, numero, "ms09.caso-revision-abierto"));
        var aviso = _outbox.Eventos.OfType<EnviarAviso>().Single();
        (aviso.RolDestino, aviso.IdColaboradorDestino, aviso.Contenido)
            .Should()
            .Be((RolColaborador.ComiteCredito, null, $"Hay un caso de precalificación por revisar: {numero}."));
    }

    [Fact]
    public async Task Al_volver_a_un_escenario_o_cambiar_los_factores_el_resultado_vuelve_a_salir_sin_otro_caso()
    {
        _reglas.Filas.Add(Datos.Regla());
        _fuentes = FuentesFalsas.Confirmada(cuota: 200);
        _fuentes.Prospecto = new(35, CondicionSocio.PorVerificar);
        await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        // MS-06 borró el resultado al elegir otro escenario y el prospecto volvió a este.
        _fuentes.Solicitud = _fuentes.Solicitud! with { SimulacionElegidaEn = DateTimeOffset.UtcNow };
        await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        // El core ya respondió.
        _fuentes.Prospecto = new(35, CondicionSocio.Socio);
        await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        _outbox.Eventos.OfType<PrecalificacionEmitida>().Should().HaveCount(3);
        _outbox.Eventos.OfType<CasoRevisionAbierto>().Should().ContainSingle();
        _outbox.Eventos.OfType<EnviarAviso>().Should().ContainSingle();
    }

    [Fact]
    public async Task Con_otra_version_de_la_regla_vuelve_a_publicar()
    {
        _reglas.Filas.Add(Datos.Regla());
        await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);
        _reglas.Filas[0].Retirar();
        _reglas.Filas.Add(Datos.Regla(version: "v2"));

        var nueva = await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        nueva.Valor.VersionReglas.Should().Be("v2");
        _outbox.Eventos.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("sin solicitud", "MS09.SOLICITUD_NO_ENCONTRADA")]
    [InlineData("sin confirmar", "MS09.SOLICITUD_SIN_CONFIRMAR")]
    [InlineData("sin ingresos", "MS09.SOLICITUD_SIN_CONFIRMAR")]
    [InlineData("sin elegida", "MS09.SIN_SIMULACION")]
    [InlineData("simulacion ausente", "MS09.SIMULACION_NO_VALIDA")]
    [InlineData("simulacion ajena", "MS09.SIMULACION_NO_VALIDA")]
    [InlineData("otra linea", "MS09.SIMULACION_NO_VALIDA")]
    [InlineData("sin regla", "MS09.SIN_REGLA")]
    [InlineData("sin prospecto", "MS09.SIN_PROSPECTO")]
    public async Task No_precalifica_ni_publica(string caso, string codigo)
    {
        if (caso != "sin regla")
        {
            _reglas.Filas.Add(Datos.Regla());
        }

        var s = _fuentes.Solicitud!;
        switch (caso)
        {
            case "sin solicitud":
                _fuentes.Solicitud = null;
                break;
            case "sin confirmar":
                _fuentes.Solicitud = s with { Estado = EstadoSolicitud.EnCaptura };
                break;
            case "sin ingresos":
                _fuentes.Solicitud = s with { IngresosMensuales = null };
                break;
            case "sin elegida":
                _fuentes.Solicitud = s with { IdSimulacionElegida = null };
                break;
            case "simulacion ausente":
                _fuentes.Simulacion = null;
                break;
            case "simulacion ajena":
                _fuentes.Simulacion = _fuentes.Simulacion! with { IdSolicitud = Guid.NewGuid() };
                break;
            case "otra linea":
                _fuentes.Simulacion = _fuentes.Simulacion! with { Linea = "VIVIENDA" };
                break;
            case "sin prospecto":
                _fuentes.Prospecto = null;
                break;
        }

        var resultado = await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        resultado.Error.Codigo.Should().Be(codigo);
        _outbox.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("MS06")]
    [InlineData("MS07")]
    [InlineData("MS04")]
    public async Task Si_un_servicio_no_responde_no_publica(string caido)
    {
        _reglas.Filas.Add(Datos.Regla());
        _fuentes.Caido = caido;

        var precalificar = () => Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        await precalificar.Should().ThrowAsync<DependenciaNoDisponibleException>();
        _outbox.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(3, "MS09.PRECALIFICACION_CAMBIO")]
    public async Task Ante_choques_relee_hasta_tres_veces(int choques, string? error)
    {
        _reglas.Filas.Add(Datos.Regla());
        for (var i = 0; i < choques; i++)
        {
            _outbox.Choques.Enqueue(() => { });
        }

        var resultado = await Precalificar.HandleAsync(new(_fuentes.IdSolicitud), Cancelacion);

        (resultado.Exito ? null : resultado.Error.Codigo).Should().Be(error);
        _outbox.Eventos.Should().HaveCount(error is null ? 1 : 0);
    }

    [Fact]
    public async Task Publica_versiones_retira_la_anterior_y_es_idempotente()
    {
        var primera = Peticion();

        var v1 = await Publicar.HandleAsync(new(primera, Datos.Comite), Cancelacion);
        var v1Repetida = await Publicar.HandleAsync(new(primera, Datos.Comite), Cancelacion);
        var v2 = await Publicar.HandleAsync(new(Peticion(), Datos.Comite), Cancelacion);

        (v1.Valor.Version, v1Repetida.Valor.Version, v2.Valor.Version).Should().Be(("v1", "v1", "v2"));
        _reglas.Filas.Should().HaveCount(2);
        _reglas.Filas.Single(r => r.Vigente).Version.Should().Be("v2");
        _reglas.Filas[0].Parametros.Should().Contain("porcentajeMaximoCuota", "0.15").And.Contain("edadMaxima", "75");
    }

    [Theory]
    [InlineData("otros valores", "MS09.REGLA_EXISTENTE")]
    [InlineData("otro colaborador", "MS09.REGLA_EXISTENTE")]
    [InlineData("sin colaborador", "MS09.SIN_COLABORADOR")]
    [InlineData("tres choques", "MS09.REGLA_CAMBIO")]
    public async Task No_publica(string caso, string codigo)
    {
        var peticion = Peticion();
        var colaborador = Datos.Comite;
        if (caso.StartsWith("otr", StringComparison.Ordinal))
        {
            await Publicar.HandleAsync(new(peticion, colaborador), Cancelacion);
        }

        if (caso == "otros valores")
        {
            peticion = peticion with { UmbralRevision = 0.8m };
        }
        else if (caso == "otro colaborador")
        {
            colaborador = Guid.NewGuid();
        }
        else if (caso == "sin colaborador")
        {
            colaborador = Guid.Empty;
        }
        else
        {
            for (var i = 0; i < 3; i++)
            {
                _reglas.Choques.Enqueue(() => { });
            }
        }

        var resultado = await Publicar.HandleAsync(new(peticion, colaborador), Cancelacion);

        resultado.Error.Codigo.Should().Be(codigo);
    }

    [Fact]
    public async Task Consulta_la_regla_vigente_o_404()
    {
        var consultar = new ObtenerReglaVigenteManejador(_reglas);

        (await consultar.HandleAsync(new(), Cancelacion)).Error.Codigo.Should().Be("MS09.SIN_REGLA");
        _reglas.Filas.Add(Datos.Regla());
        var regla = (await consultar.HandleAsync(new(), Cancelacion)).Valor;

        (regla.Version, regla.PorcentajeMaximoCuota, regla.EdadMinima, regla.EdadMaxima, regla.UmbralRevision)
            .Should()
            .Be(("v1", 0.15m, 18, 75, 0.9m));
    }

    [Theory]
    [InlineData(1.0, 18, 120, 1.0, true)]
    [InlineData(0.0001, 40, 40, 0.0001, true)]
    [InlineData(0.0, 18, 75, 0.9, false)]
    [InlineData(1.01, 18, 75, 0.9, false)]
    [InlineData(0.15, 18, 75, 0.0, false)]
    [InlineData(0.15, 18, 75, 1.01, false)]
    [InlineData(0.15, 17, 75, 0.9, false)]
    [InlineData(0.15, 18, 121, 0.9, false)]
    [InlineData(0.15, 50, 49, 0.9, false)]
    public void El_validador_de_la_regla(double porcentaje, int minima, int maxima, double umbral, bool valida) =>
        new PublicarReglaValidador()
            .Validate(new PublicarReglaPeticion(Guid.NewGuid(), (decimal)porcentaje, minima, maxima, (decimal)umbral))
            .IsValid.Should()
            .Be(valida);

    [Fact]
    public void Los_validadores_exigen_todos_los_campos()
    {
        new PublicarReglaValidador()
            .Validate(new PublicarReglaPeticion(null, null, null, null, null))
            .Errors.Should()
            .HaveCount(5);
        var precalificar = new PrecalificarValidador();
        precalificar.Validate(new PrecalificarPeticion(Guid.NewGuid())).IsValid.Should().BeTrue();
        precalificar.Validate(new PrecalificarPeticion(null)).IsValid.Should().BeFalse();
        precalificar.Validate(new PrecalificarPeticion(Guid.Empty)).IsValid.Should().BeFalse();
    }

    private static PublicarReglaPeticion Peticion() => new(Guid.NewGuid(), 0.15m, 18, 75, 0.9m);
}
