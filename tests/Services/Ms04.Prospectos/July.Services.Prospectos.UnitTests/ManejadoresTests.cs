using July.BuildingBlocks.Core.Results;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Features.ConsultarSocio.V1;
using July.Services.Prospectos.Features.CrearProspecto.V1;
using July.Services.Prospectos.Features.ObtenerProspecto.V1;
using July.Services.Prospectos.Features.RegistrarConsentimiento.V1;
using July.Services.Prospectos.Features.RegistrarIdentidad.V1;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.TestShared;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Prospectos;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace July.Services.Prospectos.UnitTests;

public class ManejadoresTests
{
    private readonly RepositorioEnMemoria _repositorio = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly CoreFalso _core = new();
    private readonly IOptions<OpcionesSistemaCore> _opciones = Options.Create(
        new OpcionesSistemaCore { TiempoMaximoRespuesta = TimeSpan.FromMilliseconds(100) }
    );

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(TipoCanal.Web)]
    [InlineData(TipoCanal.Whatsapp)]
    public async Task Paso_5_crea_el_prospecto_y_reintentar_no_duplica(TipoCanal canal)
    {
        var comando = new CrearProspectoComando(
            Guid.NewGuid(),
            canal,
            canal == TipoCanal.Whatsapp ? Datos.Telefono() : null
        );

        var primero = await CrearAsync(comando);
        var segundo = await CrearAsync(comando);

        primero.Valor.IdProspecto.Should().Be(comando.IdProspecto);
        segundo.Valor.Should().Be(primero.Valor);
        _repositorio.Prospectos.Should().HaveCount(1);
        _repositorio.Guardados.Should().Be(1);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Paso_5_si_otra_peticion_gana_el_alta_devuelve_su_prospecto()
    {
        _repositorio.Ganador = Datos.Web();

        var resultado = await CrearAsync(new(_repositorio.Ganador.IdProspecto, TipoCanal.Web));

        resultado.Valor.Should().Be(Dtos.V1.ProspectoDto.De(_repositorio.Ganador));
        _repositorio.Prospectos.Should().ContainSingle();
    }

    [Fact]
    public async Task Paso_5_WhatsApp_reutiliza_el_prospecto_del_mismo_telefono()
    {
        var telefono = Datos.Telefono();
        var primero = await CrearAsync(new(Guid.NewGuid(), TipoCanal.Whatsapp, telefono));

        var otro = await CrearAsync(new(Guid.NewGuid(), TipoCanal.Whatsapp, telefono));

        otro.Valor.IdProspecto.Should().Be(primero.Valor.IdProspecto);
        _repositorio.Prospectos.Should().HaveCount(1);
    }

    [Fact]
    public async Task Paso_5_un_telefono_escrito_en_la_web_no_entrega_el_prospecto_de_otro()
    {
        var telefono = Datos.Telefono();
        var web = Agregar(Datos.ConConsentimiento());
        web.RegistrarIdentidad(null, null, null, telefono);

        var nuevo = await CrearAsync(new(Guid.NewGuid(), TipoCanal.Whatsapp, telefono));

        nuevo.Valor.IdProspecto.Should().NotBe(web.IdProspecto);
    }

    [Fact]
    public async Task Paso_20_registra_el_consentimiento_aceptado()
    {
        var prospecto = Agregar(Datos.Web());

        var resultado = await ConsentirAsync(prospecto, true);

        resultado.Valor.ConsentimientoAceptado.Should().BeTrue();
        resultado.Valor.VersionAviso.Should().Be(Datos.Version);
        resultado.Valor.Canal.Should().Be(TipoCanal.Web);
        resultado.Valor.FechaConsentimiento.Should().NotBeNull();
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<ConsentimientoAceptado>();
        evento.Which.IdProspecto.Should().Be(prospecto.IdProspecto);
        evento.Which.VersionAviso.Should().Be(Datos.Version);
        _repositorio.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task Repetir_la_respuesta_no_publica_de_nuevo_y_otra_version_si()
    {
        var prospecto = Agregar(Datos.Web());
        var primero = await ConsentirAsync(prospecto, true);

        var repetido = await ConsentirAsync(prospecto, true);

        repetido.Valor.FechaConsentimiento.Should().Be(primero.Valor.FechaConsentimiento);
        _publicador.Eventos.Should().HaveCount(1);
        _repositorio.Guardados.Should().Be(1);

        await ConsentirAsync(prospecto, true, "v2");
        _publicador.Eventos.Should().HaveCount(2).And.AllBeOfType<ConsentimientoAceptado>();
    }

    [Fact]
    public async Task Paso_20e_el_rechazo_inicial_se_guarda_sin_evento()
    {
        var prospecto = Agregar(Datos.Web());

        var resultado = await ConsentirAsync(prospecto, false);

        resultado.Valor.ConsentimientoAceptado.Should().BeFalse();
        resultado.Valor.FechaConsentimiento.Should().NotBeNull();
        _publicador.Eventos.Should().BeEmpty();
        _repositorio.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task Paso_36k_y_38k_el_retiro_publica_el_evento_y_avisa_al_delegado()
    {
        var prospecto = Agregar(Datos.ConConsentimiento());

        await ConsentirAsync(prospecto, false);
        await ConsentirAsync(prospecto, false);

        _publicador.Eventos.Should().HaveCount(2);
        _publicador.Eventos[0].Should().BeOfType<ConsentimientoRetirado>();
        var aviso = _publicador.Eventos[1].Should().BeOfType<EnviarAviso>().Which;
        aviso.RolDestino.Should().Be(RolColaborador.ProteccionDatos);
        aviso.ClaveEnrutamiento.Should().Be("ms13.enviar-aviso");
    }

    [Fact]
    public async Task Los_casos_de_uso_de_un_prospecto_que_no_existe_fallan_con_NoEncontrado()
    {
        var id = Guid.NewGuid();
        Error[] errores =
        [
            (await Consentimiento().HandleAsync(new(id, true, Datos.Version), Cancelacion)).Error,
            (await Identidad().HandleAsync(new(id, "Ana"), Cancelacion)).Error,
            (await Socio().HandleAsync(new(id), Cancelacion)).Error,
            (await new ObtenerProspectoManejador(_repositorio).HandleAsync(new(id), Cancelacion)).Error,
        ];

        errores.Select(e => e.Codigo).Should().AllBe("MS04.PROSPECTO_NO_ENCONTRADO");
        errores.Select(e => e.Tipo).Should().AllBeEquivalentTo(TipoError.NoEncontrado);
    }

    [Fact]
    public async Task Obtener_devuelve_los_datos_del_prospecto()
    {
        var prospecto = Agregar(Datos.Whatsapp());

        var resultado = await new ObtenerProspectoManejador(_repositorio).HandleAsync(
            new(prospecto.IdProspecto),
            Cancelacion
        );

        resultado.Valor.Telefono.Should().Be(prospecto.Telefono);
    }

    [Fact]
    public async Task Sin_consentimiento_no_se_piden_datos_ni_se_llama_al_core()
    {
        var prospecto = Agregar(Datos.Whatsapp());

        var identidad = await Identidad().HandleAsync(new(prospecto.IdProspecto, "Ana", Datos.Cedula()), Cancelacion);
        var socio = await Socio().HandleAsync(new(prospecto.IdProspecto), Cancelacion);

        identidad.Error.Codigo.Should().Be("MS04.SIN_CONSENTIMIENTO");
        identidad.Error.Tipo.Should().Be(TipoError.Conflicto);
        socio.Error.Should().Be(identidad.Error);
        _core.Llamadas.Should().Be(0);
        prospecto.Nombres.Should().BeNull();
        _repositorio.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task Pasos_14_a_19_guardan_la_identidad_y_publican_la_cedula_validada_una_vez()
    {
        var cedula = Datos.Cedula();
        var prospecto = Agregar(Datos.ConConsentimiento());
        var comando = new RegistrarIdentidadComando(
            prospecto.IdProspecto,
            "Ana Prueba",
            cedula,
            Datos.Correo(),
            Datos.Telefono()
        );

        var resultado = await Identidad().HandleAsync(comando, Cancelacion);
        await Identidad().HandleAsync(comando, Cancelacion);

        resultado.Valor.Cedula.Should().Be(cedula);
        resultado.Valor.CedulaOrigen.Should().Be(OrigenDato.Declarado);
        _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<IdentidadValidada>();
    }

    [Fact]
    public async Task Sin_cedula_no_se_llama_al_core_ni_se_publica()
    {
        var prospecto = Agregar(Datos.ConConsentimiento());

        var resultado = await Identidad().HandleAsync(new(prospecto.IdProspecto, "Ana"), Cancelacion);

        resultado.Exito.Should().BeTrue();
        _core.Llamadas.Should().Be(0);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Paso_19c_una_cedula_no_valida_no_guarda_nada(bool malFormada)
    {
        _core.CedulaValida = false;
        var prospecto = Agregar(Datos.ConConsentimiento());

        var resultado = await Identidad()
            .HandleAsync(new(prospecto.IdProspecto, "Ana", malFormada ? "123" : Datos.Cedula()), Cancelacion);

        resultado.Error.Codigo.Should().Be("MS04.CEDULA_NO_VALIDA");
        resultado.Error.Tipo.Should().Be(TipoError.Validacion);
        _core.Llamadas.Should().Be(malFormada ? 0 : 1);
        prospecto.Nombres.Should().BeNull();
        _repositorio.Guardados.Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Si_el_core_no_responde_a_tiempo_no_se_guarda_la_identidad(bool colgado)
    {
        (_core.Colgado, _core.Falla) = (colgado, !colgado);
        var prospecto = Agregar(Datos.ConConsentimiento());

        var resultado = await Identidad().HandleAsync(new(prospecto.IdProspecto, "Ana", Datos.Cedula()), Cancelacion);

        resultado.Error.Codigo.Should().Be("MS04.CORE_NO_DISPONIBLE");
        resultado.Error.Tipo.Should().Be(TipoError.Externo);
        prospecto.Nombres.Should().BeNull();
        _repositorio.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task Si_quien_llama_cancela_no_se_disfraza_de_fallo_del_core()
    {
        _core.Colgado = true;
        var prospecto = Agregar(Datos.ConConsentimiento(Datos.Whatsapp()));
        using var cancelacion = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));
        var manejador = new ConsultarSocioManejador(
            _repositorio,
            _core,
            _publicador,
            Options.Create(new OpcionesSistemaCore()),
            NullLogger<ConsultarSocioManejador>.Instance
        );

        var consultar = () => manejador.HandleAsync(new(prospecto.IdProspecto), cancelacion.Token);

        await consultar.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task En_WhatsApp_otro_telefono_se_rechaza()
    {
        var prospecto = Agregar(Datos.ConConsentimiento(Datos.Whatsapp()));

        var resultado = await Identidad()
            .HandleAsync(new(prospecto.IdProspecto, Telefono: Datos.Telefono()), Cancelacion);

        resultado.Error.Codigo.Should().Be("MS04.TELEFONO_DEL_CANAL");
        resultado.Error.Tipo.Should().Be(TipoError.Validacion);
    }

    [Fact]
    public async Task Paso_30_y_31_devuelven_condicion_y_fecha_de_ingreso_y_publican_al_reconocer()
    {
        _core.Condicion = CondicionSocio.Socio;
        _core.FechaIngreso = new DateOnly(2018, 3, 4);
        var prospecto = Agregar(Datos.ConConsentimiento(Datos.Whatsapp()));

        var resultado = await Socio().HandleAsync(new(prospecto.IdProspecto), Cancelacion);
        await Socio().HandleAsync(new(prospecto.IdProspecto), Cancelacion);

        resultado.Valor.Should().Be(new Dtos.V1.SocioDto(CondicionSocio.Socio, new DateOnly(2018, 3, 4)));
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<SocioReconocido>().Which;
        evento.FechaIngresoSocio.Should().Be(new DateOnly(2018, 3, 4));
    }

    [Fact]
    public async Task Un_no_socio_se_guarda_sin_publicar()
    {
        var prospecto = Agregar(Datos.ConConsentimiento(Datos.Whatsapp()));

        var resultado = await Socio().HandleAsync(new(prospecto.IdProspecto), Cancelacion);

        resultado.Valor.CondicionSocio.Should().Be(CondicionSocio.NoSocio);
        _publicador.Eventos.Should().BeEmpty();
        _repositorio.Guardados.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Paso_31i_si_vence_el_tiempo_o_el_core_falla_queda_por_verificar(bool colgado)
    {
        (_core.Colgado, _core.Falla) = (colgado, !colgado);
        var prospecto = Agregar(Datos.ConConsentimiento(Datos.Whatsapp()));

        var resultado = await Socio().HandleAsync(new(prospecto.IdProspecto), Cancelacion);

        resultado.Valor.CondicionSocio.Should().Be(CondicionSocio.PorVerificar);
        _publicador.Eventos.Should().BeEmpty();
        _repositorio.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task Paso_30j_sin_cedula_ni_telefono_queda_por_verificar_sin_llamar_al_core()
    {
        var prospecto = Agregar(Datos.ConConsentimiento());

        var resultado = await Socio().HandleAsync(new(prospecto.IdProspecto), Cancelacion);

        resultado.Valor.CondicionSocio.Should().Be(CondicionSocio.PorVerificar);
        _core.Llamadas.Should().Be(0);
    }

    private Prospecto Agregar(Prospecto prospecto)
    {
        _repositorio.Agregar(prospecto);
        return prospecto;
    }

    private Task<Result<Dtos.V1.ProspectoDto>> CrearAsync(CrearProspectoComando comando) =>
        new CrearProspectoManejador(_repositorio).HandleAsync(comando, Cancelacion);

    private RegistrarConsentimientoManejador Consentimiento() => new(_repositorio, _publicador);

    private Task<Result<Dtos.V1.ProspectoDto>> ConsentirAsync(
        Prospecto prospecto,
        bool aceptado,
        string version = Datos.Version
    ) => Consentimiento().HandleAsync(new(prospecto.IdProspecto, aceptado, version), Cancelacion);

    private RegistrarIdentidadManejador Identidad() =>
        new(_repositorio, _core, _publicador, _opciones, NullLogger<RegistrarIdentidadManejador>.Instance);

    private ConsultarSocioManejador Socio() =>
        new(_repositorio, _core, _publicador, _opciones, NullLogger<ConsultarSocioManejador>.Instance);
}
