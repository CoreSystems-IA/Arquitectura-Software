using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Features.ConfirmarCita.V1;
using July.Services.Agenda.Features.ConsultarAgenda.V1;
using July.Services.Agenda.Features.ConsultarCita.V1;
using July.Services.Agenda.Features.PublicarAgencia.V1;
using July.Services.Agenda.Features.PublicarHorarios.V1;
using July.Services.Agenda.Features.ReprogramarCita.V1;
using July.Services.Agenda.Features.ReservarCita.V1;
using July.Services.Agenda.Models;
using July.Services.Agenda.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Agenda.UnitTests;

public class ManejadoresTests
{
    private static readonly Guid Id = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Lead = new("22222222-2222-2222-2222-222222222222");

    private readonly AgendaEnMemoria _agenda = AgendaEnMemoria.Con(Datos.Horario(), Datos.Horario(6), Datos.Horario(7));
    private readonly RelojFijo _reloj = new(Datos.Ahora);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task C2_y_C3_reservar_publica_el_evento_y_avisa_a_la_agencia_con_hora_de_Ecuador()
    {
        var cita = (await ReservarAsync()).Valor;
        var repetida = (await ReservarAsync()).Valor;

        repetida.Should().Be(cita);
        cita.Should().Be(new CitaDto(Id, Lead, Datos.Agencia, Datos.Horario(), EstadoCita.Reservada));
        _agenda.Eventos.Should().HaveCount(2);
        _agenda.Eventos[0].Should().BeOfType<CitaReservada>().Which.FechaHora.Should().Be(Datos.Horario());
        var aviso = _agenda.Eventos[1].Should().BeOfType<EnviarAviso>().Which;
        (aviso.RolDestino, aviso.Agencia).Should().Be((RolColaborador.Agencia, Datos.Agencia));
        aviso.Contenido.Should().Be("Cita reservada en la agencia Matriz Loja: 05/01/2027 a las 10:00.");
    }

    [Fact]
    public async Task Repetir_el_identificador_con_otros_datos_es_409()
    {
        await ReservarAsync();

        (await ReservarAsync(fecha: Datos.Horario(6))).Error.Codigo.Should().Be("MS10.CITA_EXISTENTE");
        (await ReservarAsync(lead: Guid.NewGuid())).Error.Codigo.Should().Be("MS10.CITA_EXISTENTE");
    }

    [Theory]
    [InlineData(5, 16, Datos.Agencia, "MS10.HORARIO_NO_PUBLICADO")]
    [InlineData(3, 15, Datos.Agencia, "MS10.HORARIO_PASADO")]
    [InlineData(5, 15, "OTRA", "MS10.AGENCIA_NO_ENCONTRADA")]
    public async Task C1_no_reserva_fuera_de_la_agenda_publicada(int dia, int hora, string agencia, string codigo)
    {
        var resultado = await ReservarAsync(fecha: Datos.Horario(dia, hora), agencia: agencia);

        resultado.Error.Codigo.Should().Be(codigo);
        _agenda.Citas.Should().BeEmpty();
        _agenda.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Un_horario_ocupado_es_409_y_una_agencia_inactiva_404()
    {
        await ReservarAsync();

        (await ReservarAsync(Guid.NewGuid())).Error.Codigo.Should().Be("MS10.HORARIO_OCUPADO");

        _agenda.Agencias[Datos.Agencia].Actualizar("Matriz Loja", false);
        (await ReservarAsync(Guid.NewGuid(), Datos.Horario(6))).Error.Tipo.Should().Be(TipoError.NoEncontrado);
    }

    [Fact]
    public async Task Si_otra_peticion_igual_se_adelanta_devuelve_la_cita_sin_repetir_eventos()
    {
        _agenda.Choques.Enqueue(() =>
            _agenda.Citas.Add(Id, Cita.Reservar(Id, Lead, Datos.Agencia, Datos.Horario(), Datos.Ahora))
        );

        (await ReservarAsync()).Exito.Should().BeTrue();
        _agenda.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Ante_choques_seguidos_se_rinde_con_409()
    {
        for (var i = 0; i < 3; i++)
        {
            _agenda.Choques.Enqueue(() => { });
        }

        (await ReservarAsync()).Error.Codigo.Should().Be("MS10.CAMBIO");
    }

    [Fact]
    public async Task C2_y_C3_reprogramar_libera_el_horario_y_confirmar_publica_una_vez()
    {
        await ReservarAsync();
        _agenda.Eventos.Clear();

        (await ReprogramarAsync(Datos.Horario())).Valor.Estado.Should().Be(EstadoCita.Reservada);
        _agenda.Eventos.Should().BeEmpty();

        (await ReprogramarAsync(Datos.Horario(6))).Valor.Estado.Should().Be(EstadoCita.Reprogramada);
        await ReprogramarAsync(Datos.Horario(6));
        _agenda.Eventos.Should().HaveCount(2);
        _agenda.Eventos[0].Should().BeOfType<CitaReprogramada>().Which.FechaHora.Should().Be(Datos.Horario(6));
        _agenda
            .Eventos[1]
            .Should()
            .BeOfType<EnviarAviso>()
            .Which.Contenido.Should()
            .Be("Cita reprogramada en la agencia Matriz Loja: 06/01/2027 a las 10:00.");
        (await AgendaAsync()).Valor.Horarios.Should().Equal(Datos.Horario(), Datos.Horario(7));

        (await ConfirmarAsync()).Valor.Estado.Should().Be(EstadoCita.Confirmada);
        (await ConfirmarAsync()).Valor.Estado.Should().Be(EstadoCita.Confirmada);
        _agenda.Eventos.OfType<CitaConfirmada>().Should().ContainSingle();
        (await ObtenerAsync(Id)).Valor.Estado.Should().Be(EstadoCita.Confirmada);
    }

    [Fact]
    public async Task No_reprograma_a_un_horario_no_disponible_ni_una_cita_que_no_existe()
    {
        (await ReprogramarAsync(Datos.Horario(6))).Error.Codigo.Should().Be("MS10.CITA_NO_ENCONTRADA");
        (await ConfirmarAsync()).Error.Codigo.Should().Be("MS10.CITA_NO_ENCONTRADA");
        (await ObtenerAsync(Id)).Error.Codigo.Should().Be("MS10.CITA_NO_ENCONTRADA");

        await ReservarAsync();
        await ReservarAsync(Guid.NewGuid(), Datos.Horario(6));

        (await ReprogramarAsync(Datos.Horario(6))).Error.Codigo.Should().Be("MS10.HORARIO_OCUPADO");
        (await ReprogramarAsync(Datos.Horario(8))).Error.Codigo.Should().Be("MS10.HORARIO_NO_PUBLICADO");
        (await ReprogramarAsync(Datos.Horario(3))).Error.Codigo.Should().Be("MS10.HORARIO_PASADO");
    }

    [Fact]
    public async Task Reprogramar_y_confirmar_releen_si_otra_escritura_se_adelanta()
    {
        await ReservarAsync();
        _agenda.Eventos.Clear();
        _agenda.Choques.Enqueue(() => { });
        _agenda.Choques.Enqueue(() => { });

        (await ReprogramarAsync(Datos.Horario(6))).Exito.Should().BeTrue();
        _agenda.Eventos.Should().HaveCount(2);

        for (var i = 0; i < 3; i++)
        {
            _agenda.Choques.Enqueue(() => { });
        }

        (await ConfirmarAsync()).Error.Codigo.Should().Be("MS10.CAMBIO");
        for (var i = 0; i < 3; i++)
        {
            _agenda.Choques.Enqueue(() => { });
        }

        (await ReprogramarAsync(Datos.Horario(7))).Error.Codigo.Should().Be("MS10.CAMBIO");
    }

    [Fact]
    public async Task Las_citas_de_un_lead_salen_por_fecha()
    {
        var lead = Guid.NewGuid();
        foreach (var dia in new[] { 7, 5 })
        {
            var cita = Models.Cita.Reservar(Guid.NewGuid(), lead, Datos.Agencia, Datos.Horario(dia), Datos.Ahora);
            _agenda.Citas.Add(cita.IdCita, cita);
        }

        var manejador = new ListarCitasManejador(_agenda);

        (await manejador.HandleAsync(new(lead), Cancelacion))
            .Valor.Select(c => c.FechaHora)
            .Should()
            .Equal(Datos.Horario(5), Datos.Horario(7));
        (await manejador.HandleAsync(new(Guid.NewGuid()), Cancelacion)).Valor.Should().BeEmpty();
    }

    [Fact]
    public async Task C1_la_agenda_da_los_libres_y_futuros_por_fecha_hasta_20()
    {
        var muchos = AgendaEnMemoria.Con([.. Enumerable.Range(5, 25).Select(d => Datos.Horario(d))]);
        var manejador = new ConsultarAgendaManejador(muchos, _reloj);

        var cercanos = await manejador.HandleAsync(new(Datos.Agencia, Datos.Horario(1), null), Cancelacion);
        var rango = await manejador.HandleAsync(new(Datos.Agencia, Datos.Horario(6), Datos.Horario(7)), Cancelacion);
        _reloj.Ahora = Datos.Horario(28);
        var futuros = await manejador.HandleAsync(new(Datos.Agencia, Datos.Horario(1), null), Cancelacion);

        cercanos.Valor.Horarios.Should().HaveCount(20).And.BeInAscendingOrder();
        rango.Valor.Horarios.Should().Equal(Datos.Horario(6), Datos.Horario(7));
        futuros.Valor.Horarios.Should().Equal(Datos.Horario(29));
        (await manejador.HandleAsync(new("OTRA", Datos.Horario(), null), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS10.AGENCIA_NO_ENCONTRADA");
    }

    [Fact]
    public async Task C1_publicar_horarios_no_repite_los_que_ya_existen()
    {
        var manejador = new PublicarHorariosManejador(_agenda, _reloj);
        var comando = new PublicarHorariosComando(
            Datos.Agencia,
            [Datos.Horario(8), Datos.Horario()],
            Datos.Personal,
            Datos.Agencia
        );
        _agenda.Choques.Enqueue(() => _agenda.Horarios.Add((Datos.Agencia, Datos.Horario(8))));

        var resultado = await manejador.HandleAsync(comando, Cancelacion);

        resultado.Valor.Horarios.Should().Equal(Datos.Horario(), Datos.Horario(8));
        _agenda.Horarios.Should().HaveCount(4);
    }

    [Fact]
    public async Task No_publica_horarios_sin_colaborador_o_en_una_agencia_desconocida_o_inactiva()
    {
        var manejador = new PublicarHorariosManejador(_agenda, _reloj);
        Task<Result<HorariosDto>> Publicar(string agencia, Guid quien) =>
            manejador.HandleAsync(new(agencia, [Datos.Horario(8)], quien, agencia), Cancelacion);

        (await Publicar(Datos.Agencia, Guid.Empty)).Error.Codigo.Should().Be("MS10.SIN_COLABORADOR");
        (await Publicar("OTRA", Datos.Personal)).Error.Codigo.Should().Be("MS10.AGENCIA_NO_ENCONTRADA");
        _agenda.Agencias[Datos.Agencia].Actualizar("Matriz Loja", false);
        (await Publicar(Datos.Agencia, Datos.Personal)).Error.Codigo.Should().Be("MS10.AGENCIA_NO_ENCONTRADA");
        _agenda.Horarios.Should().HaveCount(3);
    }

    [Theory]
    [InlineData(null, Datos.Agencia)]
    [InlineData("OTRA", Datos.Agencia)]
    [InlineData("loja", Datos.Agencia)]
    [InlineData(Datos.Agencia, "NO_EXISTE")]
    public async Task C1_solo_publica_en_la_agencia_de_su_token(string? delToken, string agencia)
    {
        var resultado = await new PublicarHorariosManejador(_agenda, _reloj).HandleAsync(
            new(agencia, [Datos.Horario(8)], Datos.Personal, delToken),
            Cancelacion
        );

        resultado.Error.Codigo.Should().Be("MS10.OTRA_AGENCIA");
        resultado.Error.Tipo.Should().Be(TipoError.Prohibido);
        _agenda.Horarios.Should().HaveCount(3);
    }

    [Fact]
    public async Task El_catalogo_de_agencias_se_crea_cambia_y_lista_solo_las_activas()
    {
        var publicar = new PublicarAgenciaManejador(_agenda);
        var listar = new ListarAgenciasManejador(_agenda);
        _agenda.Choques.Enqueue(() => _agenda.Agencias.Add("SUR", new("SUR", "Otra", true)));

        (await publicar.HandleAsync(new("SUR", "Sur", true), Cancelacion)).Valor.Nombre.Should().Be("Sur");
        await publicar.HandleAsync(new(Datos.Agencia, "Matriz Loja", false), Cancelacion);

        (await listar.HandleAsync(new(), Cancelacion)).Valor.Select(a => a.Codigo).Should().Equal("SUR");
        (await publicar.HandleAsync(new("loja!", "x", true), Cancelacion)).Error.Tipo.Should().Be(TipoError.Validacion);
        for (var i = 0; i < 3; i++)
        {
            _agenda.Choques.Enqueue(() => { });
        }

        (await publicar.HandleAsync(new("SUR", "Sur", true), Cancelacion)).Error.Codigo.Should().Be("MS10.CAMBIO");
    }

    [Theory]
    [InlineData("2027-01-05T15:00:00Z", true)]
    [InlineData("2027-01-04T12:00:00Z", false)]
    [InlineData("2027-01-05T15:00:00", false)]
    [InlineData(null, false)]
    public void Los_horarios_publicados_son_futuros_y_con_zona(string? horario, bool valido) =>
        new PublicarHorariosValidador(_reloj)
            .Validate(new PublicarHorariosPeticion([horario]))
            .IsValid.Should()
            .Be(valido);

    [Fact]
    public void Se_publican_de_1_a_200_horarios_sin_repetir_el_instante()
    {
        var validador = new PublicarHorariosValidador(_reloj);
        bool Vale(IEnumerable<DateTimeOffset> horarios) =>
            validador.Validate(new PublicarHorariosPeticion([.. horarios.Select(h => h.ToString("O"))])).IsValid;
        var doscientos = Enumerable.Range(1, 200).Select(m => Datos.Horario().AddMinutes(m)).ToList();

        Vale(doscientos).Should().BeTrue();
        Vale(doscientos.Append(Datos.Horario())).Should().BeFalse();
        Vale([]).Should().BeFalse();
        Vale([Datos.Horario(), Datos.Horario().ToOffset(TimeSpan.FromHours(-5))]).Should().BeFalse();
        validador.Validate(new PublicarHorariosPeticion(null)).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Los_demas_validadores_exigen_sus_campos()
    {
        new ReservarCitaValidador()
            .Validate(new ReservarCitaPeticion(null, null, null, null))
            .Errors.Should()
            .HaveCount(4);
        new ReservarCitaValidador()
            .Validate(new ReservarCitaPeticion(Guid.Empty, Guid.Empty, "12345678901", "2027-01-05T15:00:00"))
            .Errors.Should()
            .HaveCount(4);
        new ReservarCitaValidador()
            .Validate(new ReservarCitaPeticion(Id, Lead, Datos.Agencia, "2027-01-05T15:00:00Z"))
            .IsValid.Should()
            .BeTrue();
        new ReprogramarCitaValidador().Validate(new ReprogramarCitaPeticion(null)).IsValid.Should().BeFalse();
        new PublicarAgenciaValidador().Validate(new PublicarAgenciaPeticion(" ", null)).Errors.Should().HaveCount(2);
        new PublicarAgenciaValidador()
            .Validate(new PublicarAgenciaPeticion(new string('a', 121), true))
            .IsValid.Should()
            .BeFalse();
    }

    private Task<Result<CitaDto>> ReservarAsync(
        Guid? id = null,
        DateTimeOffset? fecha = null,
        Guid? lead = null,
        string agencia = Datos.Agencia
    ) =>
        new ReservarCitaManejador(_agenda, _agenda, _agenda, _reloj).HandleAsync(
            new(id ?? Id, lead ?? Lead, agencia, fecha ?? Datos.Horario()),
            Cancelacion
        );

    private Task<Result<CitaDto>> ReservarAsync(Guid id, DateTimeOffset fecha) => ReservarAsync((Guid?)id, fecha);

    private Task<Result<CitaDto>> ReprogramarAsync(DateTimeOffset fecha) =>
        new ReprogramarCitaManejador(_agenda, _agenda, _agenda, _reloj).HandleAsync(new(Id, fecha), Cancelacion);

    private Task<Result<CitaDto>> ConfirmarAsync() =>
        new ConfirmarCitaManejador(_agenda, _agenda, _agenda, _reloj).HandleAsync(new(Id), Cancelacion);

    private Task<Result<CitaDto>> ObtenerAsync(Guid id) =>
        new ObtenerCitaManejador(_agenda).HandleAsync(new(id), Cancelacion);

    private Task<Result<HorariosDto>> AgendaAsync() =>
        new ConsultarAgendaManejador(_agenda, _reloj).HandleAsync(new(Datos.Agencia, Datos.Ahora, null), Cancelacion);
}
