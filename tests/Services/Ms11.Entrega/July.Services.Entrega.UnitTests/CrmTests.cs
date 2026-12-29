using July.BuildingBlocks.Core.Messaging;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Features.ConsultarEntregas.V1;
using July.Services.Entrega.Features.GenerarFicha.V1;
using July.Services.Entrega.Features.RecibirEvento.V1;
using July.Services.Entrega.Features.ReintentarEntrega.V1;
using July.Services.Entrega.Features.SincronizarCrm.V1;
using July.Services.Entrega.Models;
using July.Services.Entrega.Shared.Clients;
using July.Services.Entrega.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Prospectos;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace July.Services.Entrega.UnitTests;

public class CrmTests
{
    private readonly FichasEnMemoria _fichas = new();
    private readonly ReglasEnMemoria _reglas = new();
    private readonly FuentesFalsas _fuentes = new();
    private readonly CrmFalso _crm = new();
    private readonly RelojFijo _reloj = new(Datos.Ahora);
    private readonly OpcionesCrm _opciones = new() { MaxIntentos = 3 };
    private readonly SincronizacionesEnMemoria _entregas;

    public CrmTests() => _entregas = new(_fichas);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pasos_7_a_12_el_lead_llega_al_CRM_una_vez_y_vuelve_solo_si_cambia_algo()
    {
        var lead = await ArmarAsync();

        (await EnviarAsync(lead)).Should().BeTrue();
        (await EnviarAsync(lead)).Should().BeFalse();

        var fila = _entregas.Filas.Single();
        (fila.Estado, fila.IdCrm, fila.ProximoIntento)
            .Should()
            .Be((EstadoSincronizacion.Sincronizado, "CRM-1", (DateTimeOffset?)null));
        var evento = _fichas.Eventos.OfType<LeadSincronizado>().Single();
        (evento.IdLead, evento.IdCrm, evento.Linea, evento.Estado)
            .Should()
            .Be((lead, "CRM-1", "MICRO", EstadoLead.Precalificado));
        _crm.Registros["CRM-1"].Cedula.Should().Be(Datos.Cedula);
        _crm.Registros["CRM-1"].ToString().Should().NotContain(Datos.Cedula);

        // El asesor no lo guarda el CRM; la cita sí.
        _fichas.Filas.Single().Revisar(_reloj.Ahora);
        await GenerarAsync(lead);
        (await EnviarAsync(lead)).Should().BeFalse();
        await RecibirAsync(new CitaReservada(Guid.NewGuid(), lead, "LOJA", Datos.Ahora.AddDays(1)));
        await GenerarAsync(lead);
        (await EnviarAsync(lead)).Should().BeTrue();
        _crm.Registros.Should().ContainSingle().Which.Value.Agencia.Should().Be("LOJA");
    }

    [Fact]
    public async Task Un_cambio_con_el_envio_en_vuelo_deja_pendiente_otro_y_no_se_duplica()
    {
        var lead = await ArmarAsync();
        _crm.AlEnviar = async () =>
        {
            await RecibirAsync(new CitaReservada(Guid.NewGuid(), lead, "LOJA", Datos.Ahora.AddDays(1)));
            await GenerarAsync(lead);
            (await EnviarAsync(lead)).Should().BeFalse("la fila sigue reclamada");
        };

        (await EnviarAsync(lead)).Should().BeTrue();
        _entregas.Filas.Single().Estado.Should().Be(EstadoSincronizacion.Pendiente);
        (await EnviarAsync(lead)).Should().BeTrue();

        _entregas.Filas.Single().Estado.Should().Be(EstadoSincronizacion.Sincronizado);
        _crm.Registros.Should().ContainSingle().Which.Value.Agencia.Should().Be("LOJA");
    }

    [Fact]
    public async Task A3_espera_cada_vez_el_doble_y_al_agotarse_avisa_hasta_que_el_jefe_reintenta()
    {
        var lead = await ArmarAsync();
        _crm.Fallos = 3;
        var fila = _entregas.Filas.Single();

        await EnviarAsync(lead);
        (fila.Intentos, fila.ProximoIntento).Should().Be((1, _reloj.Ahora.AddSeconds(30)));
        (await EnviarAsync(lead)).Should().BeFalse("todavía no toca");
        _reloj.Ahora = fila.ProximoIntento!.Value;
        await EnviarAsync(lead);
        fila.ProximoIntento.Should().Be(_reloj.Ahora.AddSeconds(60));
        _fichas.Eventos.OfType<SincronizacionFallida>().Should().BeEmpty();
        _reloj.Ahora = fila.ProximoIntento!.Value;
        await EnviarAsync(lead);

        fila.Estado.Should().Be(EstadoSincronizacion.Fallido);
        _fichas.Eventos.OfType<SincronizacionFallida>().Single().IdLead.Should().Be(lead);
        var aviso = _fichas.Eventos.OfType<EnviarAviso>().Single(a => a.Contenido.Contains("CRM"));
        aviso.RolDestino.Should().Be(RolColaborador.JefeComercial);
        Datos.Personales.Should().NotContain(d => aviso.Contenido.Contains(d));
        var fallidas = await new ListarEntregasManejador(_entregas).HandleAsync(
            new(EstadoSincronizacion.Fallido),
            Cancelacion
        );
        fallidas.Valor.Should().ContainSingle().Which.Estado.Should().Be("FALLIDO");

        (await ReintentarAsync(lead)).Valor.Estado.Should().Be("PENDIENTE");
        (await EnviarAsync(lead)).Should().BeTrue();
        (await ReintentarAsync(lead)).Valor.Estado.Should().Be("SINCRONIZADO");
    }

    [Fact]
    public async Task Si_el_proceso_cae_tras_crear_en_el_CRM_el_siguiente_intento_lo_encuentra()
    {
        var lead = await ArmarAsync();
        _crm.AlEnviar = () => throw new OperationCanceledException("se cae el proceso");

        await FluentActions.Awaiting(() => EnviarAsync(lead)).Should().ThrowAsync<OperationCanceledException>();
        (await EnviarAsync(lead)).Should().BeFalse("la reclamación no ha vencido");
        _reloj.Ahora += SincronizarCrmManejador.Vuelo;

        (await EnviarAsync(lead)).Should().BeTrue();
        _crm.Registros.Should().ContainSingle();
        _entregas.Filas.Single().IdCrm.Should().Be("CRM-1");
    }

    [Fact]
    public async Task Dos_leads_del_mismo_prospecto_comparten_registro_sin_repetir_idCRM()
    {
        var primero = await ArmarAsync();
        var segundo = await ArmarAsync();
        await EnviarAsync(primero);
        (await EnviarAsync(segundo)).Should().BeTrue();

        var fila = _entregas.Filas.Single(f => f.IdLead == segundo);
        (fila.IdCrm, fila.IdCrmCompartido, fila.Estado)
            .Should()
            .Be(((string?)null, "CRM-1", EstadoSincronizacion.Sincronizado));
        _fichas.Eventos.OfType<LeadSincronizado>().Single(e => e.IdLead == segundo).IdCrm.Should().BeNull();
        _crm.Registros.Should().ContainSingle().Which.Value.IdLead.Should().Be(segundo);
    }

    [Fact]
    public async Task R1_retirar_el_consentimiento_cancela_el_envio_y_descarta_la_ficha()
    {
        var precalificado = Datos.Precalificado();
        await RecibirAsync(precalificado);
        await GenerarAsync(precalificado.IdLead);
        _fuentes.Consentimiento = false;
        await RecibirAsync(new ConsentimientoRetirado(precalificado.IdProspecto, "v1", TipoCanal.Whatsapp));
        _fichas.Filas.Single().ProximoIntento.Should().NotBeNull();

        await GenerarAsync(precalificado.IdLead);

        _entregas.Filas.Single().Estado.Should().Be(EstadoSincronizacion.Cancelado);
        (await EnviarAsync(precalificado.IdLead)).Should().BeFalse();
        _crm.Envios.Should().Be(0);
        _fichas.Filas.Single().Cedula.Should().BeNull();
        (await ReintentarAsync(precalificado.IdLead)).Error.Codigo.Should().Be("MS11.ENTREGA_CANCELADA");
    }

    [Fact]
    public async Task Antes_de_llamar_al_CRM_se_comprueba_el_consentimiento_y_sin_MS04_no_se_envia()
    {
        var lead = await ArmarAsync();
        _fuentes.Caido = "MS04";
        (await EnviarAsync(lead)).Should().BeFalse();
        var fila = _entregas.Filas.Single();
        (fila.Intentos, fila.ProximoIntento).Should().Be((0, _reloj.Ahora.AddSeconds(30)));

        _reloj.Ahora = fila.ProximoIntento!.Value;
        _fuentes.Caido = null;
        _fuentes.Consentimiento = false;
        (await EnviarAsync(lead)).Should().BeFalse();

        fila.Estado.Should().Be(EstadoSincronizacion.Cancelado);
        _crm.Envios.Should().Be(0);
        _fichas.Filas.Single().Nombres.Should().BeNull();
    }

    [Fact]
    public async Task Sin_envio_reintentar_es_404_y_si_otra_replica_reclama_no_se_envia()
    {
        (await ReintentarAsync(Guid.NewGuid())).Error.Codigo.Should().Be("MS11.ENTREGA_NO_ENCONTRADA");
        var lead = await ArmarAsync();
        _fichas.Choques = 1;
        (await ReintentarAsync(lead)).Error.Codigo.Should().Be("MS11.ENTREGA_CAMBIO");
        _fichas.Choques = 1;

        (await EnviarAsync(lead)).Should().BeFalse();
        _crm.Envios.Should().Be(0);
    }

    [Theory]
    [InlineData("Production", false, 0, false)]
    [InlineData("Development", true, 0, false)]
    [InlineData("Development", false, 1, false)]
    [InlineData("Development", false, 0, true)]
    public async Task El_CRM_simulado_falla_como_se_configure_y_nunca_va_en_produccion(
        string entorno,
        bool siempre,
        int iniciales,
        bool acepta
    )
    {
        var crm = new CrmSimulado(
            Options.Create(new OpcionesCrmSimulado { FallarSiempre = siempre, FallosIniciales = iniciales }),
            new Entorno(entorno)
        );

        var buscar = () => crm.BuscarLeadAsync("1", "2", Cancelacion);

        if (acepta)
        {
            (await buscar()).Should().BeNull();
        }
        else
        {
            await buscar.Should().ThrowAsync<CrmNoDisponibleException>();
        }
    }

    /// <summary>SCRUM-46, pasos 53 a 55, con el CRM caído en el primer intento.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task El_estado_final_llega_al_CRM_y_se_avisa_al_asesor_una_vez(bool leidoAntesDelAviso)
    {
        const string motivo = "Eligió otra entidad";
        var lead = await ArmarAsync();
        await EnviarAsync(lead);
        var asesor = Guid.NewGuid();
        var cerrado = new LeadCerrado(lead, Guid.NewGuid(), Guid.NewGuid(), asesor, EstadoLead.Perdido)
        {
            OcurridoEn = _reloj.Ahora,
        };
        (_fuentes.EstadoDelLead, _fuentes.MotivoCierre) = (EstadoLead.Perdido, motivo);
        if (leidoAntesDelAviso)
        {
            // Otro cambio hace releer MS-05 antes de que llegue LeadCerrado.
            await RecibirAsync(new CitaReservada(Guid.NewGuid(), lead, "LOJA", Datos.Ahora.AddDays(1)));
            await GenerarAsync(lead);
            await EnviarAsync(lead);
            Cierres().Should().BeEmpty();
        }

        await RecibirAsync(cerrado);
        await GenerarAsync(lead);
        _crm.Fallos = 1;
        await EnviarAsync(lead);
        Cierres().Should().BeEmpty();
        _reloj.Ahora += TimeSpan.FromHours(1);
        await EnviarAsync(lead);
        await RecibirAsync(cerrado);
        await GenerarAsync(lead);
        await EnviarAsync(lead);

        var enviado = _crm.Registros.Should().ContainSingle().Which.Value;
        (enviado.Estado, enviado.MotivoCierre, enviado.CerradoEn)
            .Should()
            .Be((EstadoLead.Perdido, motivo, cerrado.OcurridoEn));
        enviado.ToString().Should().NotContain(motivo);
        Cierres().Should().ContainSingle().Which.IdColaboradorDestino.Should().Be(asesor);
        _fichas
            .Eventos.Select(e => System.Text.Json.JsonSerializer.Serialize(e, e.GetType()))
            .Should()
            .NotContain(c => c.Contains("entidad", StringComparison.Ordinal));
    }

    private IEnumerable<EnviarAviso> Cierres() =>
        _fichas.Eventos.OfType<EnviarAviso>().Where(a => a.Contenido.Contains("cerrado", StringComparison.Ordinal));

    private async Task<Guid> ArmarAsync()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        await GenerarAsync(evento.IdLead);
        return evento.IdLead;
    }

    private async Task RecibirAsync(IntegrationEvent evento)
    {
        await new RecibirEventoManejador(_fichas, _reloj).HandleAsync(new(evento), Cancelacion);
        await _fichas.GuardarAsync(Cancelacion);
    }

    private Task<July.BuildingBlocks.Core.Results.Result<bool>> GenerarAsync(Guid lead) =>
        new GenerarFichaManejador(
            _fichas,
            _reglas,
            _fuentes,
            _fuentes,
            _fuentes,
            _fuentes,
            _entregas,
            _fichas,
            _reloj,
            Datos.Cifrador(),
            NullLogger<GenerarFichaManejador>.Instance
        ).HandleAsync(new(lead), Cancelacion);

    private async Task<bool> EnviarAsync(Guid lead) =>
        (
            await new SincronizarCrmManejador(
                _entregas,
                _fichas,
                _fuentes,
                _crm,
                _fichas,
                _reloj,
                Options.Create(_opciones),
                NullLogger<SincronizarCrmManejador>.Instance
            ).HandleAsync(new(lead), Cancelacion)
        ).Valor;

    private Task<July.BuildingBlocks.Core.Results.Result<Dtos.V1.EntregaDto>> ReintentarAsync(Guid lead) =>
        new ReintentarEntregaManejador(_entregas, _reloj).HandleAsync(new(lead), Cancelacion);

    private sealed class Entorno(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;

        public string ApplicationName { get; set; } = "prueba";

        public string ContentRootPath { get; set; } = ".";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
