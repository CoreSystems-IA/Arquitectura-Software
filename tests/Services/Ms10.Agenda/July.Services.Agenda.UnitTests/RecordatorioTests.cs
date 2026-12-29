using July.Services.Agenda.Features.ProgramarRecordatorio.V1;
using July.Services.Agenda.Features.RegistrarAsesor.V1;
using July.Services.Agenda.Features.VencerRecordatorio.V1;
using July.Services.Agenda.Models;
using July.Services.Agenda.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Options;

namespace July.Services.Agenda.UnitTests;

public class RecordatorioTests
{
    private static readonly Guid Id = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Lead = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Asesor = new("33333333-3333-3333-3333-333333333333");
    private static readonly TimeSpan Plazo = TimeSpan.FromHours(24);

    private readonly AgendaEnMemoria _agenda = new();
    private readonly RelojFijo _reloj = new(Datos.Ahora);

    public RecordatorioTests() =>
        _agenda.Citas[Id] = Cita.Reservar(Id, Lead, Datos.Agencia, Datos.Horario(10), Datos.Ahora);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Solo_el_asesor_del_lead_programa_y_la_fecha_va_antes_de_la_cita()
    {
        (await ProgramarAsync(Datos.Ahora.AddDays(1))).Error.Codigo.Should().Be("MS10.NO_ES_SU_LEAD");
        await AsignarAsync(Asesor, Datos.Ahora);
        await AsignarAsync(Guid.NewGuid(), Datos.Ahora.AddMinutes(-1));

        (await ProgramarAsync(Datos.Ahora)).Error.Codigo.Should().Be("MS10.RECORDATORIO_NO_VALIDO");
        (await ProgramarAsync(Datos.Horario(10))).Error.Codigo.Should().Be("MS10.RECORDATORIO_NO_VALIDO");
        (await ProgramarAsync(Datos.Ahora.AddDays(1))).Exito.Should().BeTrue();
    }

    [Fact]
    public async Task El_recordatorio_sale_una_vez_y_la_falta_de_respuesta_una_por_plazo_hasta_la_cita()
    {
        await AsignarAsync(Asesor, Datos.Ahora);
        await ProgramarAsync(Datos.Ahora.AddDays(1));

        for (var hora = 0; hora <= 24 * 8; hora++)
        {
            _reloj.Ahora = Datos.Ahora.AddHours(hora);
            await VencerAsync();
            await VencerAsync();
        }

        _agenda.Eventos.OfType<RecordatorioVencido>().Should().ContainSingle();
        _agenda
            .Eventos.OfType<RecordatorioSinRespuesta>()
            .Select(e => e.OcurridoEn)
            .Should()
            .Equal(Enumerable.Range(2, 5).Select(d => Datos.Ahora.AddDays(d)));
        _agenda.Citas[Id].ProximoAvisoEn.Should().BeNull();
    }

    [Fact]
    public async Task Si_otra_replica_gana_no_se_publica_dos_veces()
    {
        await AsignarAsync(Asesor, Datos.Ahora);
        await ProgramarAsync(Datos.Ahora.AddDays(1));
        _reloj.Ahora = Datos.Ahora.AddDays(1);
        _agenda.Choques.Enqueue(() => { });

        (await VencerAsync()).Should().BeFalse();
        _agenda.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Confirmar_o_reprogramar_corta_el_ciclo(bool confirma)
    {
        await AsignarAsync(Asesor, Datos.Ahora);
        await ProgramarAsync(Datos.Ahora.AddDays(1));
        var cita = _agenda.Citas[Id];
        if (confirma)
        {
            cita.ActualizarEstado(EstadoCita.Confirmada);
        }
        else
        {
            cita.Reprogramar(Datos.Horario(12));
            cita.FechaRecordatorio.Should().BeNull();
        }

        _reloj.Ahora = Datos.Ahora.AddDays(3);

        (await VencerAsync()).Should().BeFalse();
        _agenda.Eventos.Should().BeEmpty();
    }

    private Task<July.BuildingBlocks.Core.Results.Result<July.Services.Agenda.Dtos.V1.CitaDto>> ProgramarAsync(
        DateTimeOffset fecha
    ) => new ProgramarRecordatorioManejador(_agenda, _reloj).HandleAsync(new(Id, fecha, Asesor), Cancelacion);

    private async Task AsignarAsync(Guid asesor, DateTimeOffset en)
    {
        await new RegistrarAsesorManejador(_agenda).HandleAsync(
            new(new AsesorAsignado(Lead, asesor, Guid.NewGuid(), en, en.AddHours(1))),
            Cancelacion
        );
        await _agenda.GuardarAsync(Cancelacion);
    }

    private async Task<bool> VencerAsync() =>
        (
            await new VencerRecordatorioManejador(
                _agenda,
                _agenda,
                _reloj,
                Options.Create(new OpcionesAgenda { PlazoRespuesta = Plazo })
            ).HandleAsync(new(Id), Cancelacion)
        ).Valor;
}
