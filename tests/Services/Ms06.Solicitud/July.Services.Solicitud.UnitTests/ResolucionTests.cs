using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Solicitudes;
using July.Services.Solicitudes.Dtos.V1;
using July.Services.Solicitudes.Features.CambiarLinea.V1;
using July.Services.Solicitudes.Features.RegistrarAsesor.V1;
using July.Services.Solicitudes.Features.RegistrarDocumento.V1;
using July.Services.Solicitudes.Features.ResolverSolicitud.V1;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.TestShared;

namespace July.Services.Solicitudes.UnitTests;

/// <summary>SCRUM-46, CU-08 flujo 3, pasos 40 a 48.</summary>
public class ResolucionTests
{
    private static readonly Guid Asesor = new("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset Ahora = new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);

    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RepositorioEnMemoria _repositorio;

    public ResolucionTests() => _repositorio = new(_publicador);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task El_recorrido_registra_envia_y_resuelve_con_un_evento_por_paso()
    {
        var id = await SembrarAsync();

        await DocumentoAsync(id, "Cédula");
        var repetido = await DocumentoAsync(id, " Cédula ");
        await EnviarAsync(id);
        await EnviarAsync(id);
        // Un documento ya recibido se puede repetir en cualquier estado.
        (await DocumentoAsync(id, "Cédula")).Exito.Should().BeTrue();
        (await DocumentoAsync(id, "Rol de pagos")).Error.Codigo.Should().Be("MS06.SOLICITUD_EN_RESOLUCION");
        await ResolverAsync(id, EstadoSolicitud.Aprobada);
        var otraVez = await ResolverAsync(id, EstadoSolicitud.Aprobada);
        (await ResolverAsync(id, EstadoSolicitud.Negada)).Error.Codigo.Should().Be("MS06.SOLICITUD_YA_RESUELTA");
        (await EnviarAsync(id)).Valor.Estado.Should().Be(EstadoSolicitud.Aprobada);

        repetido.Valor.Documentos.Should().Equal("Cédula");
        otraVez.Valor.Estado.Should().Be(EstadoSolicitud.Aprobada);
        _publicador.Eventos.OfType<SolicitudEnResolucion>().Should().ContainSingle();
        _publicador
            .Eventos.OfType<SolicitudResuelta>()
            .Should()
            .ContainSingle()
            .Which.Estado.Should()
            .Be(EstadoSolicitud.Aprobada);
        var aviso = _publicador.Eventos.OfType<EnviarAviso>().Should().ContainSingle().Which;
        aviso.RolDestino.Should().Be(RolColaborador.ComiteCredito);
    }

    [Theory]
    [InlineData(ResultadoPrecalificacion.ARevisar, true)]
    [InlineData(ResultadoPrecalificacion.NoApto, false)]
    public async Task Al_Comite_solo_va_lo_apto_o_a_revisar(ResultadoPrecalificacion resultado, bool va)
    {
        var id = await SembrarAsync(resultado);

        var envio = await EnviarAsync(id);

        envio.Exito.Should().Be(va);
        if (!va)
        {
            envio.Error.Codigo.Should().Be("MS06.SIN_PRECALIFICACION");
            _publicador.Eventos.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task Solo_el_asesor_del_lead_y_nunca_fuera_de_orden()
    {
        var id = await SembrarAsync();
        (await DocumentoAsync(id, "Cédula", Guid.NewGuid())).Error.Codigo.Should().Be("MS06.NO_ES_SU_LEAD");
        (await EnviarAsync(id, Guid.NewGuid())).Error.Codigo.Should().Be("MS06.NO_ES_SU_LEAD");
        (await ResolverAsync(id, EstadoSolicitud.Aprobada)).Error.Codigo.Should().Be("MS06.SOLICITUD_NO_EN_RESOLUCION");

        // Reasignado: el anterior ya no puede.
        await AsignarAsync(_repositorio.Filas[id].IdLead, Guid.NewGuid(), Ahora.AddHours(1));
        (await DocumentoAsync(id, "Cédula")).Error.Codigo.Should().Be("MS06.NO_ES_SU_LEAD");
        (await EnviarAsync(id)).Error.Codigo.Should().Be("MS06.NO_ES_SU_LEAD");

        var enCaptura = await Datos.CompletaAsync();
        _repositorio.Sembrar(enCaptura);
        await AsignarAsync(enCaptura.IdLead, Asesor, Ahora);
        (await DocumentoAsync(enCaptura.IdSolicitud, "Cédula"))
            .Error.Codigo.Should()
            .Be("MS06.SOLICITUD_SIN_CONFIRMAR");
        (await EnviarAsync(enCaptura.IdSolicitud)).Error.Codigo.Should().Be("MS06.SOLICITUD_SIN_CONFIRMAR");
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Lo_que_no_existe_es_404_y_un_choque_se_reintenta()
    {
        (await DocumentoAsync(Guid.NewGuid(), "Cédula")).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await EnviarAsync(Guid.NewGuid())).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await ResolverAsync(Guid.NewGuid(), EstadoSolicitud.Negada)).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (
            await new ResolverSolicitudManejador(_repositorio, _publicador, TimeProvider.System).HandleAsync(
                new(Guid.NewGuid(), EstadoSolicitud.Negada, Guid.Empty),
                Cancelacion
            )
        )
            .Error.Codigo.Should()
            .Be("MS06.SIN_COLABORADOR");
        var id = await SembrarAsync();

        _repositorio.Choques.Enqueue(() => { });
        (await EnviarAsync(id)).Exito.Should().BeTrue();
        _repositorio.Choques.Enqueue(() => { });
        (await ResolverAsync(id, EstadoSolicitud.Negada)).Exito.Should().BeTrue();

        _publicador.Eventos.Should().HaveCount(3);
    }

    [Fact]
    public async Task Un_aviso_de_asignacion_viejo_no_pisa_al_nuevo()
    {
        var lead = Guid.NewGuid();
        var nuevo = Guid.NewGuid();

        await AsignarAsync(lead, nuevo, Ahora);
        await AsignarAsync(lead, Guid.NewGuid(), Ahora.AddHours(-1));
        await AsignarAsync(lead, nuevo, Ahora);

        _repositorio.Asesores[lead].IdAsesor.Should().Be(nuevo);
    }

    [Theory]
    [InlineData(EstadoSolicitud.EnCaptura)]
    [InlineData(EstadoSolicitud.EnResolucion)]
    [InlineData(EstadoSolicitud.Aprobada)]
    public async Task El_modelo_no_salta_ni_retrocede(EstadoSolicitud destino)
    {
        var solicitud = await Datos.PrecalificadaAsync();
        if (destino != EstadoSolicitud.Aprobada)
        {
            solicitud.ActualizarEstado(EstadoSolicitud.EnResolucion);
        }

        var cambiar = () => solicitud.ActualizarEstado(destino);

        cambiar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task En_resolucion_ya_no_cambian_la_linea_ni_la_precalificacion()
    {
        var id = await SembrarAsync();
        await EnviarAsync(id);
        var solicitud = _repositorio.Filas[id];

        var cambio = await new CambiarLineaManejador(_repositorio, new CatalogoFalso()).HandleAsync(
            new(id, "VIVIENDA"),
            Cancelacion
        );
        var registrada = solicitud.RegistrarPrecalificacion(
            new(solicitud.IdLead, id, ResultadoPrecalificacion.NoApto, "v2")
            {
                IdSimulacion = solicitud.IdSimulacionElegida,
                IdRegla = Guid.NewGuid(),
                OcurridoEn = DateTimeOffset.UtcNow.AddDays(1),
                CapacidadPago = 1m,
                Factores = [],
            }
        );

        cambio.Error.Codigo.Should().Be("MS06.SOLICITUD_EN_RESOLUCION");
        registrada.Should().BeFalse();
        var cambiar = () => solicitud.CambiarLinea("VIVIENDA", true, true);
        cambiar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Los_validadores_piden_documento_y_resolucion()
    {
        var documento = new RegistrarDocumentoValidador();
        documento.Validate(new RegistrarDocumentoPeticion(" ")).IsValid.Should().BeFalse();
        documento.Validate(new RegistrarDocumentoPeticion(new string('a', 151))).IsValid.Should().BeFalse();
        documento.Validate(new RegistrarDocumentoPeticion(new string('a', 150))).IsValid.Should().BeTrue();
        var resolucion = new ResolverSolicitudValidador();
        resolucion.Validate(new ResolverSolicitudPeticion("NEGADA")).IsValid.Should().BeTrue();
        resolucion.Validate(new ResolverSolicitudPeticion("CONFIRMADA")).IsValid.Should().BeFalse();
        resolucion.Validate(new ResolverSolicitudPeticion(null)).IsValid.Should().BeFalse();
    }

    private async Task<Guid> SembrarAsync(ResultadoPrecalificacion resultado = ResultadoPrecalificacion.Apto)
    {
        var solicitud = await Datos.PrecalificadaAsync(resultado);
        _repositorio.Sembrar(solicitud);
        await AsignarAsync(solicitud.IdLead, Asesor, Ahora);
        return solicitud.IdSolicitud;
    }

    private Task<Result<bool>> AsignarAsync(Guid lead, Guid asesor, DateTimeOffset en) =>
        new RegistrarAsesorManejador(_repositorio).HandleAsync(
            new(new AsesorAsignado(lead, asesor, Guid.NewGuid(), en, en.AddHours(1))),
            Cancelacion
        );

    private Task<Result<ResolucionDto>> DocumentoAsync(Guid id, string documento, Guid? asesor = null) =>
        new RegistrarDocumentoManejador(_repositorio, TimeProvider.System).HandleAsync(
            new(id, documento, asesor ?? Asesor),
            Cancelacion
        );

    private Task<Result<ResolucionDto>> EnviarAsync(Guid id, Guid? asesor = null) =>
        new EnviarAResolucionManejador(_repositorio, _publicador, TimeProvider.System).HandleAsync(
            new(id, asesor ?? Asesor),
            Cancelacion
        );

    private Task<Result<ResolucionDto>> ResolverAsync(Guid id, EstadoSolicitud estado) =>
        new ResolverSolicitudManejador(_repositorio, _publicador, TimeProvider.System).HandleAsync(
            new(id, estado, Guid.NewGuid()),
            Cancelacion
        );
}
