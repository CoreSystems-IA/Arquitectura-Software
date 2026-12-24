using July.Services.Shared.Simulaciones;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Features.CalcularSimulacion.V1;
using July.Services.Simulaciones.Features.ConsultarSimulacion.V1;
using July.Services.Simulaciones.Features.SugerirAlternativa.V1;
using July.Services.Simulaciones.Models;
using July.Services.Simulaciones.TestShared;

namespace July.Services.Simulaciones.UnitTests;

public class ManejadoresTests
{
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly CatalogoFalso _lineas = new();
    private readonly RepositorioEnMemoria _repositorio;

    public ManejadoresTests() => _repositorio = new(_publicador);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private CalcularSimulacionManejador Calcular => new(_repositorio, _lineas, _publicador, TimeProvider.System);

    private SugerirAlternativaManejador Sugerir => new(_repositorio, _lineas, _publicador, TimeProvider.System);

    [Fact]
    public async Task C2_y_C4_copia_la_tasa_y_la_version_y_publica()
    {
        var comando = Comando();

        var s = (await Calcular.HandleAsync(comando, Cancelacion)).Valor;

        (s.Tasa, s.VersionLinea, s.IdLineaVersion).Should().Be((0.16m, "v1", _lineas.Linea!.IdLineaVersion));
        s.Origen.Should().Be(OrigenSimulacion.Solicitada);
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<SimulacionCalculada>().Which;
        (evento.IdSimulacion, evento.IdSolicitud, evento.Linea, evento.VersionLinea, evento.ClaveEnrutamiento)
            .Should()
            .Be((s.IdSimulacion, s.IdSolicitud, "MICRO", "v1", "ms07.simulacion-calculada"));
        (evento.Monto, evento.Plazo, evento.CuotaMensual, evento.TotalPagar)
            .Should()
            .Be((5000m, 24, 244.82m, 5945.56m));
    }

    [Fact]
    public async Task C3_la_segunda_es_comparada_y_se_listan_juntas()
    {
        var solicitud = Guid.NewGuid();
        await Calcular.HandleAsync(Comando(solicitud: solicitud), Cancelacion);
        var segunda = await Calcular.HandleAsync(Comando(solicitud: solicitud, plazo: 12), Cancelacion);

        var todas = await new ListarSimulacionesManejador(_repositorio).HandleAsync(new(solicitud), Cancelacion);

        segunda.Valor.Origen.Should().Be(OrigenSimulacion.Comparada);
        todas.Valor.Select(s => s.Plazo).Should().Equal(24, 12);
    }

    [Fact]
    public async Task Repetir_devuelve_la_guardada_aunque_cambie_la_tasa_y_sin_otro_evento()
    {
        var comando = Comando();
        var primera = (await Calcular.HandleAsync(comando, Cancelacion)).Valor;
        _lineas.Linea = Datos.Linea(0.20m, "v2");
        _lineas.Caido = true;

        var repetida = (await Calcular.HandleAsync(comando, Cancelacion)).Valor;

        repetida.Should().Be(primera);
        _publicador.Eventos.Should().ContainSingle();
    }

    [Theory]
    [InlineData("solicitud")]
    [InlineData("linea")]
    [InlineData("monto")]
    [InlineData("plazo")]
    public async Task El_mismo_identificador_con_otros_datos_es_conflicto(string cambia)
    {
        var comando = Comando();
        await Calcular.HandleAsync(comando, Cancelacion);
        var otro = cambia switch
        {
            "solicitud" => comando with { IdSolicitud = Guid.NewGuid() },
            "linea" => comando with { Linea = "CONSUMO" },
            "monto" => comando with { Monto = 600 },
            _ => comando with { Plazo = 12 },
        };

        (await Calcular.HandleAsync(otro, Cancelacion)).Error.Codigo.Should().Be("MS07.SIMULACION_EXISTENTE");
    }

    [Theory]
    [InlineData(100, 24)]
    [InlineData(5000, 18)]
    public async Task A6_fuera_de_rango_devuelve_el_motivo_de_MS08(double monto, int plazo)
    {
        var resultado = await Calcular.HandleAsync(Comando(monto: (decimal)monto, plazo: plazo), Cancelacion);

        resultado.Error.Codigo.Should().Be("MS07.FUERA_DE_RANGO");
        resultado.Error.Mensaje.Should().Contain("de 500 a 20000");
        _repositorio.Filas.Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_linea_vigente_no_calcula_y_con_MS08_caido_no_guarda()
    {
        _lineas.Linea = null;
        (await Calcular.HandleAsync(Comando(), Cancelacion)).Error.Codigo.Should().Be("MS07.LINEA_NO_VIGENTE");

        _lineas.Caido = true;
        var calcular = () => Calcular.HandleAsync(Comando(), Cancelacion);

        await calcular.Should().ThrowAsync<DependenciaNoDisponibleException>();
        _repositorio.Filas.Should().BeEmpty();
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Si_otra_peticion_guarda_antes_relee_y_tras_varios_choques_es_conflicto()
    {
        var comando = Comando();
        var ganadora = Datos.Simulacion(id: comando.IdSimulacion, solicitud: comando.IdSolicitud);
        _repositorio.Choques.Enqueue(() => _repositorio.Sembrar(ganadora));

        (await Calcular.HandleAsync(comando, Cancelacion)).Valor.CalculadaEn.Should().Be(ganadora.CalculadaEn);
        _publicador.Eventos.Should().BeEmpty();

        for (var i = 0; i < 3; i++)
        {
            _repositorio.Choques.Enqueue(() => { });
        }

        (await Calcular.HandleAsync(Comando(), Cancelacion)).Error.Codigo.Should().Be("MS07.SIMULACION_CAMBIO");
    }

    [Fact]
    public async Task Paso_72l_guarda_y_publica_la_alternativa_una_sola_vez()
    {
        var origen = (await Calcular.HandleAsync(Comando(), Cancelacion)).Valor;
        var comando = new SugerirAlternativaComando(origen.IdSimulacion, Guid.NewGuid(), 180);
        _lineas.Linea = Datos.Linea(version: "v2");

        var otra = (await Sugerir.HandleAsync(comando, Cancelacion)).Valor.Simulacion!;
        var repetida = (await Sugerir.HandleAsync(comando, Cancelacion)).Valor.Simulacion;

        (otra.Plazo, otra.VersionLinea, otra.Origen).Should().Be((36, "v2", OrigenSimulacion.Sugerida));
        repetida.Should().Be(otra);
        _publicador.Eventos.Should().HaveCount(2);
        (await Sugerir.HandleAsync(comando with { CapacidadPago = 100 }, Cancelacion))
            .Error.Codigo.Should()
            .Be("MS07.SIMULACION_EXISTENTE");
        (await Sugerir.HandleAsync(comando with { IdSimulacion = origen.IdSimulacion }, Cancelacion))
            .Error.Codigo.Should()
            .Be("MS07.SIMULACION_EXISTENTE");
    }

    [Fact]
    public async Task La_alternativa_falla_sin_origen_sin_linea_o_tras_choques_y_puede_no_haber()
    {
        var origen = Datos.Simulacion();
        _repositorio.Sembrar(origen);
        var comando = new SugerirAlternativaComando(origen.IdSimulacion, Guid.NewGuid(), 1);

        (await Sugerir.HandleAsync(comando, Cancelacion)).Valor.Simulacion.Should().BeNull();
        (await Sugerir.HandleAsync(comando with { IdBase = Guid.NewGuid() }, Cancelacion))
            .Error.Codigo.Should()
            .Be("MS07.SIMULACION_NO_ENCONTRADA");
        for (var i = 0; i < 3; i++)
        {
            _repositorio.Choques.Enqueue(() => { });
        }

        (await Sugerir.HandleAsync(comando with { CapacidadPago = 180 }, Cancelacion))
            .Error.Codigo.Should()
            .Be("MS07.SIMULACION_CAMBIO");
        _lineas.Linea = null;
        (await Sugerir.HandleAsync(comando, Cancelacion)).Error.Codigo.Should().Be("MS07.LINEA_NO_VIGENTE");
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Las_consultas_devuelven_lo_guardado_o_404()
    {
        var s = Datos.Simulacion();
        _repositorio.Sembrar(s);

        var leida = await new ObtenerSimulacionManejador(_repositorio).HandleAsync(new(s.IdSimulacion), Cancelacion);
        var tabla = await new GenerarTablaManejador(_repositorio).HandleAsync(new(s.IdSimulacion), Cancelacion);

        leida.Valor.TotalPagar.Should().Be(5945.56m);
        tabla.Valor.Should().HaveCount(24);
        (await new ObtenerSimulacionManejador(_repositorio).HandleAsync(new(Guid.NewGuid()), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS07.SIMULACION_NO_ENCONTRADA");
        (await new GenerarTablaManejador(_repositorio).HandleAsync(new(Guid.NewGuid()), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS07.SIMULACION_NO_ENCONTRADA");
    }

    [Fact]
    public void El_validador_del_calculo()
    {
        var validador = new CalcularSimulacionValidador();
        var vale = Comando();

        validador.Validate(vale).IsValid.Should().BeTrue();
        CalcularSimulacionComando[] malos =
        [
            vale with
            {
                IdSimulacion = null,
            },
            vale with
            {
                IdSolicitud = Guid.Empty,
            },
            vale with
            {
                Linea = "micro",
            },
            vale with
            {
                Linea = null,
            },
            vale with
            {
                Monto = 0,
            },
            vale with
            {
                Monto = 500.001m,
            },
            vale with
            {
                Monto = null,
            },
            vale with
            {
                Plazo = 0,
            },
            vale with
            {
                Plazo = 40000,
            },
        ];
        malos.Should().OnlyContain(c => !validador.Validate(c).IsValid);
    }

    [Fact]
    public void El_validador_de_la_alternativa()
    {
        var validador = new SugerirAlternativaValidador();

        validador.Validate(new SugerirAlternativaPeticion(Guid.NewGuid(), 1)).IsValid.Should().BeTrue();
        validador.Validate(new SugerirAlternativaPeticion(null, 1)).IsValid.Should().BeFalse();
        validador.Validate(new SugerirAlternativaPeticion(Guid.NewGuid(), 0)).IsValid.Should().BeFalse();
    }

    private static CalcularSimulacionComando Comando(Guid? solicitud = null, decimal monto = 5000, int plazo = 24) =>
        new(Guid.NewGuid(), solicitud ?? Guid.NewGuid(), "MICRO", monto, plazo);
}
