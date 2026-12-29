using July.Services.Asignacion.Features;
using July.Services.Asignacion.Features.ReactivarLead.V1;
using July.Services.Asignacion.Features.RecibirEvento.V1;
using July.Services.Asignacion.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Solicitudes;
using Microsoft.Extensions.Options;

namespace July.Services.Asignacion.UnitTests;

public class ReactivacionTests
{
    private static readonly DateTimeOffset Inicio = new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);

    private readonly AsignacionesEnMemoria _datos = new();
    private readonly CriteriosDoble _criterios = new();
    private readonly RelojFijo _reloj = new(Inicio);
    private readonly Guid _lead = Guid.NewGuid();
    private readonly Guid _cita = Guid.NewGuid();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cada_recordatorio_sin_respuesta_cuenta_una_vez_hasta_agotar_los_intentos()
    {
        await ActivarAsync();
        for (var n = 1; n <= 2; n++)
        {
            var sinRespuesta = SinRespuesta();
            await RecibirAsync(sinRespuesta);
            (await ReactivarAsync()).Should().BeTrue();
            // Repetido: ni otro intento ni otro evento.
            await RecibirAsync(sinRespuesta);
            (await ReactivarAsync()).Should().BeFalse();
        }

        await RecibirAsync(SinRespuesta());
        await ReactivarAsync();
        await RecibirAsync(SinRespuesta());
        await ReactivarAsync();

        _datos.Eventos.OfType<ReactivacionSolicitada>().Select(e => e.Intento).Should().Equal(1, 2);
        _datos.Eventos.OfType<ReactivacionesAgotadas>().Should().ContainSingle();
        _datos.Avisos.Should().ContainSingle().Which.Contenido.Should().Contain(_lead.ToString());
    }

    [Theory]
    [InlineData(1, "tras 1 reactivación.")]
    [InlineData(2, "tras 2 reactivaciones.")]
    public async Task El_aviso_de_agotadas_concuerda_en_numero(int maximo, string esperado)
    {
        await ActivarAsync();
        _criterios.Maximo = maximo;
        for (var n = 0; n <= maximo; n++)
        {
            await RecibirAsync(SinRespuesta());
            await ReactivarAsync();
        }

        _datos.Avisos.Should().ContainSingle().Which.Contenido.Should().EndWith(esperado);
    }

    [Fact]
    public async Task Sin_respuesta_de_MS11_no_se_pierde_ni_se_cuenta()
    {
        await ActivarAsync();
        _criterios.Maximo = null;
        await RecibirAsync(SinRespuesta());

        (await ReactivarAsync()).Should().BeFalse();
        _datos.Eventos.Should().BeEmpty();

        _criterios.Maximo = 2;
        _reloj.Ahora += TimeSpan.FromMinutes(2);
        (await ReactivarAsync()).Should().BeTrue();
        _datos.Filas.Single().Intentos.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Confirmar_o_reprogramar_corta_lo_pendiente(bool confirma)
    {
        await ActivarAsync();
        var vieja = SinRespuesta();
        await RecibirAsync(vieja);
        _reloj.Ahora += TimeSpan.FromSeconds(1);
        await RecibirAsync(
            confirma
                ? new CitaConfirmada(_cita, _lead, "LOJA", Inicio.AddDays(5)) { OcurridoEn = _reloj.Ahora }
                : new CitaReprogramada(_cita, _lead, "LOJA", Inicio.AddDays(6)) { OcurridoEn = _reloj.Ahora }
        );
        await RecibirAsync(vieja);

        (await ReactivarAsync()).Should().BeFalse();
        _datos.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Pasos_39_y_49_el_asesor_se_entera_y_la_atencion_corta_lo_pendiente()
    {
        await ActivarAsync();
        await RecibirAsync(SinRespuesta());
        var fila = _datos.Filas.Single();
        var asesor = Guid.NewGuid();
        fila.Asignar(Datos.Regla(), asesor, _reloj.Ahora);
        _reloj.Ahora += TimeSpan.FromSeconds(1);

        await RecibirAsync(
            new CitaAtendida(_cita, _lead, "LOJA", Inicio.AddDays(5), asesor) { OcurridoEn = _reloj.Ahora }
        );
        await RecibirAsync(new SolicitudResuelta(Guid.NewGuid(), _lead, EstadoSolicitud.Negada, asesor));
        // Como el consumidor: el aviso sale al guardar.
        await _datos.GuardarAsync(Cancelacion);

        (await ReactivarAsync()).Should().BeFalse();
        _datos.Avisos.Should().HaveCount(2).And.OnlyContain(a => a.IdColaboradorDestino == asesor);
        _datos.Avisos.Last().Contenido.Should().Contain("NEGADA").And.Contain(_lead.ToString());
    }

    [Fact]
    public async Task Sin_asesor_no_se_avisa()
    {
        await ActivarAsync();

        await RecibirAsync(
            new CitaAtendida(_cita, _lead, "LOJA", Inicio, Guid.NewGuid()) { OcurridoEn = _reloj.Ahora }
        );
        await RecibirAsync(new SolicitudResuelta(Guid.NewGuid(), _lead, EstadoSolicitud.Aprobada, Guid.NewGuid()));
        await _datos.GuardarAsync(Cancelacion);

        _datos.Eventos.Should().BeEmpty();
    }

    private RecordatorioSinRespuesta SinRespuesta()
    {
        _reloj.Ahora += TimeSpan.FromHours(1);
        return new(_cita, _lead, "LOJA", Inicio.AddDays(5)) { OcurridoEn = _reloj.Ahora };
    }

    private Task<July.BuildingBlocks.Core.Results.Result<bool>> ActivarAsync() =>
        RecibirAsync(new LeadSincronizado(_lead, Guid.NewGuid(), Guid.NewGuid(), "MICRO", EstadoLead.Precalificado));

    private Task<July.BuildingBlocks.Core.Results.Result<bool>> RecibirAsync(
        July.BuildingBlocks.Core.Messaging.IntegrationEvent evento
    ) =>
        new RecibirEventoManejador(_datos, _datos, _reloj, Options.Create(new OpcionesAsignacion())).HandleAsync(
            new(evento),
            Cancelacion
        );

    private async Task<bool> ReactivarAsync() =>
        (
            await new ReactivarLeadManejador(_datos, _criterios, _datos, _reloj).HandleAsync(new(_lead), Cancelacion)
        ).Valor;
}
