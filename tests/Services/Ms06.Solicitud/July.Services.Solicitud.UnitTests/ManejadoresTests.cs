using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Solicitudes;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;
using July.Services.Solicitudes.Features.CambiarLinea.V1;
using July.Services.Solicitudes.Features.ConfirmarSolicitud.V1;
using July.Services.Solicitudes.Features.ConsultarSolicitud.V1;
using July.Services.Solicitudes.Features.IniciarSolicitud.V1;
using July.Services.Solicitudes.Features.RegistrarDatos.V1;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.TestShared;

namespace July.Services.Solicitudes.UnitTests;

public class ManejadoresTests
{
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly ProspectosFalso _prospectos = new();
    private readonly CatalogoFalso _lineas = new();
    private readonly RepositorioEnMemoria _repositorio;

    public ManejadoresTests() => _repositorio = new(_publicador);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Paso_2_inicia_una_vez_por_lead()
    {
        var comando = new IniciarSolicitudComando(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MICRO");

        var primera = await IniciarAsync(comando);
        var repetida = await IniciarAsync(comando);
        var otroId = await IniciarAsync(comando with { IdSolicitud = Guid.NewGuid(), Linea = "VIVIENDA" });

        primera.Valor.Estado.Should().Be(EstadoSolicitud.EnCaptura);
        repetida.Valor.Should().Be(primera.Valor);
        otroId.Valor.Should().Be(primera.Valor);
        _repositorio.Filas.Should().ContainSingle();
    }

    [Fact]
    public async Task El_mismo_identificador_con_otro_lead_es_conflicto()
    {
        var comando = new IniciarSolicitudComando(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MICRO");
        await IniciarAsync(comando);

        var otro = await IniciarAsync(comando with { IdLead = Guid.NewGuid() });

        otro.Error.Codigo.Should().Be("MS06.SOLICITUD_EXISTENTE");
    }

    [Fact]
    public async Task No_inicia_con_una_linea_no_vigente_ni_sin_catalogo()
    {
        var comando = new IniciarSolicitudComando(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "NADA");

        (await IniciarAsync(comando)).Error.Codigo.Should().Be("MS06.LINEA_NO_VIGENTE");
        _lineas.Caido = true;
        var sinCatalogo = () => IniciarAsync(comando);

        await sinCatalogo.Should().ThrowAsync<DependenciaNoDisponibleException>();
        _repositorio.Filas.Should().BeEmpty();
    }

    [Fact]
    public async Task Iniciar_relee_si_otra_alta_se_adelanto()
    {
        var comando = new IniciarSolicitudComando(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MICRO");
        var ganadora = Datos.Solicitud(lead: comando.IdLead);
        _repositorio.Choques.Enqueue(() => _repositorio.Sembrar(ganadora));

        (await IniciarAsync(comando)).Valor.IdSolicitud.Should().Be(ganadora.IdSolicitud);
    }

    [Fact]
    public async Task Las_consultas_de_una_solicitud_inexistente_son_404()
    {
        var id = Guid.NewGuid();
        Error[] errores =
        [
            (await new ObtenerSolicitudManejador(_repositorio).HandleAsync(new(id), Cancelacion)).Error,
            (await PendienteAsync(id)).Error,
            (await ResumirAsync(id)).Error,
            (await RegistrarAsync(id, ("MONTO", "600"))).Error,
            (await ConfirmarAsync(id)).Error,
            (await CambiarAsync(id, "MICRO")).Error,
        ];

        errores.Select(e => e.Codigo).Should().AllBe("MS06.SOLICITUD_NO_ENCONTRADA");
    }

    [Fact]
    public async Task Obtener_no_llama_a_otros_servicios()
    {
        var solicitud = await SembrarCompletaAsync();
        _prospectos.Caido = _lineas.Caido = true;

        var leida = await new ObtenerSolicitudManejador(_repositorio).HandleAsync(
            new(solicitud.IdSolicitud),
            Cancelacion
        );

        leida.Valor.Should().Be(SolicitudDto.De(solicitud));
    }

    [Fact]
    public async Task Paso_4_la_identidad_solo_se_consulta_cuando_ya_esta_el_credito()
    {
        var solicitud = Sembrar(Datos.Solicitud());

        (await PendienteAsync(solicitud.IdSolicitud)).Valor.CampoPendiente.Should().Be(CampoSolicitud.Monto);
        _prospectos.Llamadas.Should().Be(0);

        _prospectos.Identidad = IdentidadProspecto.Ninguna;
        var registro = await RegistrarAsync(
            solicitud.IdSolicitud,
            ("MONTO", "5 mil"),
            ("PLAZO", "2 años"),
            ("DESTINO", "Capital")
        );

        registro.Valor.CampoPendiente.Should().Be(CampoSolicitud.Nombres);
        (await PendienteAsync(solicitud.IdSolicitud)).Valor.CampoPendiente.Should().Be(CampoSolicitud.Nombres);
    }

    [Fact]
    public async Task Paso_8_procesa_el_monto_antes_que_el_plazo_y_guarda_los_validos()
    {
        var solicitud = Sembrar(Datos.Solicitud());

        var registro = await RegistrarAsync(
            solicitud.IdSolicitud,
            ("PLAZO", "24 meses"),
            ("MONTO", "100"),
            ("DESTINO", "Capital")
        );

        registro.Valor.Errores.Should().Equal(new ErrorCampo(CampoSolicitud.Monto, "Monto fuera de Microcrédito."));
        registro.Valor.CampoPendiente.Should().Be(CampoSolicitud.Monto);
        _lineas.Consultas.Should().Equal(("MICRO", 100m, null), ("MICRO", 500m, 24));
        var fila = _repositorio.Filas[solicitud.IdSolicitud];
        (fila.Monto, fila.Plazo, fila.Destino).Should().Be((null, 24, "Capital"));
    }

    [Fact]
    public async Task Paso_32d_corrige_un_dato_ya_guardado()
    {
        var solicitud = await SembrarCompletaAsync();

        var registro = await RegistrarAsync(solicitud.IdSolicitud, ("INGRESOS_MENSUALES", "1.500,50"));

        registro.Valor.Errores.Should().BeEmpty();
        registro.Valor.CampoPendiente.Should().BeNull();
        _repositorio.Filas[solicitud.IdSolicitud].IngresosMensuales.Should().Be(1500.50m);
    }

    [Fact]
    public async Task Sin_linea_vigente_no_se_guarda_nada()
    {
        var solicitud = Sembrar(Datos.Solicitud("NADA"));

        var registro = await RegistrarAsync(solicitud.IdSolicitud, ("DESTINO", "Capital"), ("PLAZO", "12"));

        registro.Error.Codigo.Should().Be("MS06.LINEA_NO_VIGENTE");
        _repositorio.Filas[solicitud.IdSolicitud].Destino.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Si_MS04_o_MS08_no_responden_no_se_guarda_nada(bool catalogoCaido)
    {
        var solicitud = Sembrar(Datos.Solicitud());
        (_lineas.Caido, _prospectos.Caido) = (catalogoCaido, !catalogoCaido);

        var registrar = () =>
            RegistrarAsync(solicitud.IdSolicitud, ("MONTO", "600"), ("PLAZO", "12"), ("DESTINO", "Capital"));

        await registrar.Should().ThrowAsync<DependenciaNoDisponibleException>();
        _repositorio.Filas[solicitud.IdSolicitud].Monto.Should().BeNull();
    }

    [Fact]
    public async Task Registrar_relee_si_otra_escritura_se_adelanto()
    {
        var solicitud = Sembrar(Datos.Solicitud());
        var otra = Datos.Solicitud(id: solicitud.IdSolicitud);
        await otra.RegistrarDatoAsync(CampoSolicitud.Destino, "De otro", (_, _) => Task.FromResult<string?>(null));
        _repositorio.Choques.Enqueue(() => _repositorio.Sembrar(otra));

        await RegistrarAsync(solicitud.IdSolicitud, ("MONTO", "600"));

        var fila = _repositorio.Filas[solicitud.IdSolicitud];
        (fila.Monto, fila.Destino).Should().Be((600m, "De otro"));
    }

    [Fact]
    public async Task Tras_varios_choques_es_conflicto()
    {
        var solicitud = await SembrarCompletaAsync();
        for (var i = 0; i < 9; i++)
        {
            _repositorio.Choques.Enqueue(() => { });
        }

        (await RegistrarAsync(solicitud.IdSolicitud, ("MONTO", "600")))
            .Error.Codigo.Should()
            .Be("MS06.SOLICITUD_CAMBIO");
        (await ConfirmarAsync(solicitud.IdSolicitud)).Error.Codigo.Should().Be("MS06.SOLICITUD_CAMBIO");
        (await CambiarAsync(solicitud.IdSolicitud, "VIVIENDA")).Error.Codigo.Should().Be("MS06.SOLICITUD_CAMBIO");
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Paso_28_resume_con_la_linea_de_MS08_y_la_identidad_de_MS04()
    {
        var solicitud = await SembrarCompletaAsync();

        var resumen = await ResumirAsync(solicitud.IdSolicitud);

        resumen.Valor.Resumen.Should().StartWith("Línea: Microcrédito\n").And.Contain("Cédula: 0100000009");
    }

    [Fact]
    public async Task No_resume_incompleta_ni_sin_linea_vigente()
    {
        var solicitud = await SembrarCompletaAsync();
        _prospectos.Identidad = Datos.Identidad with { Correo = null };

        var falta = await ResumirAsync(solicitud.IdSolicitud);
        _prospectos.Identidad = Datos.Identidad;
        _lineas.Lineas.Clear();
        var sinLinea = await ResumirAsync(solicitud.IdSolicitud);

        (falta.Error.Codigo, falta.Error.Mensaje).Should().Be(("MS06.CAPTURA_INCOMPLETA", "Falta el dato CORREO."));
        sinLinea.Error.Codigo.Should().Be("MS06.LINEA_NO_VIGENTE");
    }

    [Fact]
    public async Task C3_confirmar_publica_SolicitudConfirmada_una_sola_vez()
    {
        var solicitud = await SembrarCompletaAsync();

        var primera = await ConfirmarAsync(solicitud.IdSolicitud);
        _prospectos.Caido = true;
        var repetida = await ConfirmarAsync(solicitud.IdSolicitud);

        primera.Valor.Estado.Should().Be(EstadoSolicitud.Confirmada);
        repetida.Valor.Should().Be(primera.Valor);
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<SolicitudConfirmada>().Which;
        (evento.IdSolicitud, evento.IdLead, evento.IdProspecto, evento.Linea)
            .Should()
            .Be((solicitud.IdSolicitud, solicitud.IdLead, solicitud.IdProspecto, "MICRO"));
    }

    [Fact]
    public async Task Dos_confirmaciones_simultaneas_publican_un_evento()
    {
        var solicitud = await SembrarCompletaAsync();
        var ganadora = await Datos.CompletaAsync();
        _repositorio.Choques.Enqueue(() =>
        {
            ganadora.ActualizarEstado(EstadoSolicitud.Confirmada);
            _repositorio.Filas[solicitud.IdSolicitud] = ganadora;
        });

        (await ConfirmarAsync(solicitud.IdSolicitud)).Valor.Estado.Should().Be(EstadoSolicitud.Confirmada);

        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task No_confirma_una_captura_incompleta()
    {
        var solicitud = await SembrarCompletaAsync();
        _prospectos.Identidad = Datos.Identidad with { Cedula = null };

        var resultado = await ConfirmarAsync(solicitud.IdSolicitud);

        resultado.Error.Mensaje.Should().Be("Falta el dato CEDULA.");
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Una_confirmada_no_admite_datos()
    {
        var solicitud = await SembrarCompletaAsync();
        await ConfirmarAsync(solicitud.IdSolicitud);

        var registro = await RegistrarAsync(solicitud.IdSolicitud, ("MONTO", "600"));

        registro.Error.Codigo.Should().Be("MS06.SOLICITUD_CONFIRMADA");
    }

    [Fact]
    public async Task A9_en_captura_borra_lo_que_no_cabe_en_la_linea_nueva()
    {
        var solicitud = await SembrarCompletaAsync();

        var cambio = await CambiarAsync(solicitud.IdSolicitud, "VIVIENDA");

        cambio.Valor.Motivo.Should().BeNull();
        (cambio.Valor.Solicitud.Linea, cambio.Valor.Solicitud.Monto, cambio.Valor.Solicitud.Plazo)
            .Should()
            .Be(("VIVIENDA", null, null));
        cambio.Valor.Solicitud.Destino.Should().NotBeNull();
        _repositorio.Filas[solicitud.IdSolicitud].Monto.Should().BeNull();
    }

    [Fact]
    public async Task A9_confirmada_conserva_los_datos_y_devuelve_el_motivo_tambien_al_repetir()
    {
        var solicitud = await SembrarCompletaAsync();
        await ConfirmarAsync(solicitud.IdSolicitud);

        var cambio = await CambiarAsync(solicitud.IdSolicitud, "VIVIENDA");
        var repetido = await CambiarAsync(solicitud.IdSolicitud, "VIVIENDA");

        cambio.Valor.Motivo.Should().Be("Monto fuera de Vivienda.");
        repetido.Valor.Should().Be(cambio.Valor);
        (cambio.Valor.Solicitud.Linea, cambio.Valor.Solicitud.Monto, cambio.Valor.Solicitud.Plazo)
            .Should()
            .Be(("VIVIENDA", 5000m, 24));
        _publicador.Eventos.Should().ContainSingle();
    }

    [Fact]
    public async Task La_misma_linea_no_cambia_nada_y_una_no_vigente_se_rechaza()
    {
        var solicitud = await SembrarCompletaAsync();
        _lineas.Caido = true;

        var misma = await CambiarAsync(solicitud.IdSolicitud, "MICRO");
        _lineas.Caido = false;
        var noVigente = await CambiarAsync(solicitud.IdSolicitud, "NADA");

        misma.Valor.Solicitud.Monto.Should().Be(5000m);
        noVigente.Error.Codigo.Should().Be("MS06.LINEA_NO_VIGENTE");
        _repositorio.Filas[solicitud.IdSolicitud].LineaCodigo.Should().Be("MICRO");
    }

    [Theory]
    [InlineData(true, true, true, "MICRO", true)]
    [InlineData(false, true, true, "MICRO", false)]
    [InlineData(true, false, true, "MICRO", false)]
    [InlineData(true, true, false, "MICRO", false)]
    [InlineData(true, true, true, "micro", false)]
    [InlineData(true, true, true, "../X", false)]
    [InlineData(true, true, true, null, false)]
    public void El_validador_de_inicio(bool solicitud, bool lead, bool prospecto, string? linea, bool vale) =>
        new IniciarSolicitudValidador()
            .Validate(
                new IniciarSolicitudComando(
                    solicitud ? Guid.NewGuid() : Guid.Empty,
                    lead ? Guid.NewGuid() : null,
                    prospecto ? Guid.NewGuid() : null,
                    linea
                )
            )
            .IsValid.Should()
            .Be(vale);

    [Theory]
    [InlineData("MICRO", true)]
    [InlineData("MICRO\n", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void El_validador_de_linea(string? linea, bool vale) =>
        new CambiarLineaValidador().Validate(new CambiarLineaPeticion(linea)).IsValid.Should().Be(vale);

    [Fact]
    public void El_validador_de_datos_solo_admite_los_propios_sin_repetir()
    {
        var validador = new RegistrarDatosValidador();
        bool Vale(params DatoPeticion?[] datos) => validador.Validate(new RegistrarDatosPeticion(datos)).IsValid;

        Vale(new("MONTO", "1"), new("PLAZO", string.Empty), new("DESTINO", "x")).Should().BeTrue();
        Vale().Should().BeFalse();
        validador.Validate(new RegistrarDatosPeticion(null)).IsValid.Should().BeFalse();
        Vale([null]).Should().BeFalse();
        Vale(new DatoPeticion("MONTO", null)).Should().BeFalse();
        Vale(new DatoPeticion(null, "1")).Should().BeFalse();
        Vale(new DatoPeticion("CEDULA", "0100000009")).Should().BeFalse();
        Vale(new DatoPeticion("monto", "1")).Should().BeFalse();
        Vale(new DatoPeticion("MONTO", new string('1', 1001))).Should().BeFalse();
        Vale(new("MONTO", "1"), new("MONTO", "2")).Should().BeFalse();
        RegistrarDatosValidador.Campo("INGRESOS_MENSUALES").Should().Be(CampoSolicitud.IngresosMensuales);
    }

    private SolicitudCredito Sembrar(SolicitudCredito solicitud)
    {
        _repositorio.Sembrar(solicitud);
        return solicitud;
    }

    private async Task<SolicitudCredito> SembrarCompletaAsync() => Sembrar(await Datos.CompletaAsync());

    private Task<Result<SolicitudDto>> IniciarAsync(IniciarSolicitudComando comando) =>
        new IniciarSolicitudManejador(_repositorio, _lineas, TimeProvider.System).HandleAsync(comando, Cancelacion);

    private Task<Result<CampoPendienteDto>> PendienteAsync(Guid id) =>
        new ConsultarCampoPendienteManejador(_repositorio, _prospectos).HandleAsync(new(id), Cancelacion);

    private Task<Result<ResumenDto>> ResumirAsync(Guid id) =>
        new ResumirSolicitudManejador(_repositorio, _prospectos, _lineas).HandleAsync(new(id), Cancelacion);

    private Task<Result<RegistroDto>> RegistrarAsync(Guid id, params (string Campo, string Valor)[] datos) =>
        new RegistrarDatosManejador(_repositorio, _prospectos, _lineas).HandleAsync(
            new(id, [.. datos.Select(d => new DatoPeticion(d.Campo, d.Valor))]),
            Cancelacion
        );

    private Task<Result<SolicitudDto>> ConfirmarAsync(Guid id) =>
        new ConfirmarSolicitudManejador(_repositorio, _prospectos, _publicador).HandleAsync(new(id), Cancelacion);

    private Task<Result<CambioLineaDto>> CambiarAsync(Guid id, string linea) =>
        new CambiarLineaManejador(_repositorio, _lineas).HandleAsync(new(id, linea), Cancelacion);
}
