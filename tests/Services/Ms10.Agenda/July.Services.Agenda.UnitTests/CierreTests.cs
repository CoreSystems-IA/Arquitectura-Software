using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Features.CerrarLead.V1;
using July.Services.Agenda.Features.ConfirmarCita.V1;
using July.Services.Agenda.Features.ConsultarCita.V1;
using July.Services.Agenda.Features.ProgramarRecordatorio.V1;
using July.Services.Agenda.Features.RegistrarAtencion.V1;
using July.Services.Agenda.Features.ReprogramarCita.V1;
using July.Services.Agenda.Features.VencerRecordatorio.V1;
using July.Services.Agenda.Models;
using July.Services.Agenda.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Notificaciones;

namespace July.Services.Agenda.UnitTests;

/// <summary>SCRUM-46: confirmar, atender y cerrar el lead.</summary>
public class CierreTests
{
    private static readonly Guid Id = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Lead = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Asesor = new("33333333-3333-3333-3333-333333333333");

    private readonly AgendaEnMemoria _agenda = AgendaEnMemoria.Con(Datos.Horario(), Datos.Horario(6));
    private readonly RelojFijo _reloj = new(Datos.Ahora);

    public CierreTests()
    {
        _agenda.Citas[Id] = Cita.Reservar(Id, Lead, Datos.Agencia, Datos.Horario(), Datos.Ahora);
        _agenda.Asesores[Lead] = AsesorLead.Nuevo(Lead, Asesor, Datos.Ahora);
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Paso_35_confirmar_avisa_a_la_agencia_una_sola_vez()
    {
        await ConfirmarAsync();
        await ConfirmarAsync();

        var aviso = _agenda.Eventos.OfType<EnviarAviso>().Should().ContainSingle().Which;
        (aviso.RolDestino, aviso.Agencia).Should().Be((RolColaborador.Agencia, Datos.Agencia));
    }

    [Fact]
    public async Task Pasos_36_a_38_atender_publica_una_vez_y_no_antes_de_la_hora()
    {
        _reloj.Ahora = Datos.Horario().AddSeconds(-1);
        (await AtenderAsync()).Error.Codigo.Should().Be("MS10.CITA_NO_ATENDIBLE");

        _reloj.Ahora = Datos.Horario();
        (await AtenderAsync()).Valor.Estado.Should().Be(EstadoCita.Atendida);
        (await AtenderAsync()).Valor.Estado.Should().Be(EstadoCita.Atendida);

        _agenda.Eventos.OfType<CitaAtendida>().Should().ContainSingle().Which.IdLead.Should().Be(Lead);
    }

    [Theory]
    [InlineData("OTRA")]
    [InlineData(null)]
    public async Task Solo_atiende_la_agencia_de_la_cita(string? agencia)
    {
        _reloj.Ahora = Datos.Horario();

        (await AtenderAsync(agencia)).Error.Codigo.Should().Be("MS10.OTRA_AGENCIA");
        _agenda.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Atender_una_cita_que_no_existe_es_404_y_un_choque_se_reintenta()
    {
        _reloj.Ahora = Datos.Horario();
        var manejador = new RegistrarAtencionManejador(_agenda, _agenda, _reloj);
        (await manejador.HandleAsync(new(Guid.NewGuid(), Datos.Agencia, Asesor), Cancelacion))
            .Error.Tipo.Should()
            .Be(TipoError.NoEncontrado);

        _agenda.Choques.Enqueue(() => { });
        (await AtenderAsync()).Exito.Should().BeTrue();
        _agenda.Eventos.Should().ContainSingle();
    }

    [Fact]
    public async Task Sin_colaborador_en_el_token_no_se_atiende()
    {
        var manejador = new RegistrarAtencionManejador(_agenda, _agenda, _reloj);

        (await manejador.HandleAsync(new(Id, Datos.Agencia, Guid.Empty), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS10.SIN_COLABORADOR");
        _agenda.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Una_cita_atendida_no_se_confirma_ni_se_reprograma_ni_se_recuerda()
    {
        _reloj.Ahora = Datos.Horario();
        await AtenderAsync();
        _agenda.Eventos.Clear();

        (await ConfirmarAsync()).Error.Codigo.Should().Be("MS10.CITA_ATENDIDA");
        (await ReprogramarAsync(Datos.Horario(6))).Error.Codigo.Should().Be("MS10.CITA_ATENDIDA");
        _agenda.Citas[Id].ProgramarRecordatorio(Datos.Ahora.AddHours(1), Datos.Ahora).Should().BeFalse();
        var reprogramar = () => _agenda.Citas[Id].Reprogramar(Datos.Horario(6));
        var confirmar = () => _agenda.Citas[Id].ActualizarEstado(EstadoCita.Confirmada);
        reprogramar.Should().Throw<InvalidOperationException>();
        confirmar.Should().Throw<InvalidOperationException>();
        _agenda.Eventos.Should().BeEmpty();
    }

    /// <summary>Confirmar gana al vencimiento del recordatorio, también si llegan a la vez.</summary>
    [Fact]
    public async Task Confirmar_y_vencer_a_la_vez_no_recuerda_una_cita_confirmada()
    {
        _agenda.Citas[Id].ProgramarRecordatorio(Datos.Ahora.AddHours(1), Datos.Ahora);
        _reloj.Ahora = Datos.Ahora.AddHours(2);
        _agenda.Choques.Enqueue(() => _agenda.Citas[Id].ActualizarEstado(EstadoCita.Confirmada));

        await new VencerRecordatorioManejador(
            _agenda,
            _agenda,
            _reloj,
            Microsoft.Extensions.Options.Options.Create(new OpcionesAgenda())
        ).HandleAsync(new(Id), Cancelacion);

        _agenda.Eventos.Should().BeEmpty();
        _agenda.Citas[Id].Estado.Should().Be(EstadoCita.Confirmada);
    }

    [Fact]
    public async Task Un_lead_cerrado_deja_de_recordarse_aunque_el_aviso_llegue_dos_veces()
    {
        _agenda.Citas[Id].ProgramarRecordatorio(Datos.Ahora.AddHours(1), Datos.Ahora);

        await CerrarAsync();
        await CerrarAsync();

        _agenda.Citas[Id].ProximoAvisoEn.Should().BeNull();
        var programar = await new ProgramarRecordatorioManejador(_agenda, _reloj).HandleAsync(
            new(Id, Datos.Ahora.AddHours(3), Asesor),
            Cancelacion
        );
        programar.Error.Codigo.Should().Be("MS10.RECORDATORIO_NO_VALIDO");
    }

    [Fact]
    public async Task El_cierre_que_se_adelanta_a_la_asignacion_no_se_pierde()
    {
        _agenda.Asesores.Clear();

        await CerrarAsync();
        _agenda.Asesores[Lead].Cambiar(Asesor, Datos.Ahora);

        (_agenda.Asesores[Lead].IdAsesor, _agenda.Asesores[Lead].CerradoEn).Should().Be((Asesor, Datos.Ahora));
    }

    [Fact]
    public async Task El_asesor_solo_ve_las_citas_de_sus_leads_y_la_agencia_las_suyas()
    {
        var listar = new ListarCitasManejador(_agenda);
        (await listar.HandleAsync(new(Lead, Asesor), Cancelacion)).Valor.Should().ContainSingle();
        (await listar.HandleAsync(new(Lead, Guid.NewGuid()), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS10.NO_ES_SU_LEAD");

        var agencia = new ListarCitasDeAgenciaManejador(_agenda);
        (await agencia.HandleAsync(new(Datos.Agencia, Datos.Ahora, Datos.Horario(9)), Cancelacion))
            .Valor.Should()
            .ContainSingle();
        (await agencia.HandleAsync(new("OTRA", Datos.Ahora, Datos.Horario(9)), Cancelacion)).Valor.Should().BeEmpty();
    }

    private Task<Result<CitaDto>> ConfirmarAsync() =>
        new ConfirmarCitaManejador(_agenda, _agenda, _agenda, _reloj).HandleAsync(new(Id), Cancelacion);

    private Task<Result<CitaDto>> ReprogramarAsync(DateTimeOffset fecha) =>
        new ReprogramarCitaManejador(_agenda, _agenda, _agenda, _reloj).HandleAsync(new(Id, fecha), Cancelacion);

    private Task<Result<CitaDto>> AtenderAsync(string? agencia = Datos.Agencia) =>
        new RegistrarAtencionManejador(_agenda, _agenda, _reloj).HandleAsync(new(Id, agencia, Asesor), Cancelacion);

    /// <summary>Guarda como el consumidor.</summary>
    private async Task CerrarAsync()
    {
        await new CerrarLeadManejador(_agenda).HandleAsync(
            new(
                new LeadCerrado(Lead, Guid.NewGuid(), Guid.NewGuid(), Asesor, EstadoLead.Perdido)
                {
                    OcurridoEn = Datos.Ahora,
                }
            ),
            Cancelacion
        );
        await ((July.Services.Agenda.Contracts.ICitaRepositorio)_agenda).GuardarAsync(Cancelacion);
    }
}
