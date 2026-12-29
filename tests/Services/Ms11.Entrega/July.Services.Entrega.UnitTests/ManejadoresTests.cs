using System.Net;
using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Features.ConsultarFicha.V1;
using July.Services.Entrega.Features.ConsultarRegla.V1;
using July.Services.Entrega.Features.GenerarFicha.V1;
using July.Services.Entrega.Features.PublicarRegla.V1;
using July.Services.Entrega.Features.RecibirEvento.V1;
using July.Services.Entrega.Models;
using July.Services.Entrega.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace July.Services.Entrega.UnitTests;

public class ManejadoresTests
{
    private readonly FichasEnMemoria _fichas = new();
    private readonly ReglasEnMemoria _reglas = new();
    private readonly FuentesFalsas _fuentes = new();
    private readonly RelojFijo _reloj = new(Datos.Ahora);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pasos_1_a_6_arman_priorizan_y_publican()
    {
        _reglas.Filas.Add(Datos.Regla());
        var evento = Datos.Precalificado();
        await RecibirAsync(new CitaReservada(Guid.NewGuid(), evento.IdLead, "LOJA", Datos.Ahora.AddDays(1)));
        await RecibirAsync(evento);

        (await GenerarAsync(evento.IdLead)).Should().BeTrue();

        var ficha = _fichas.Filas.Should().ContainSingle().Subject;
        (ficha.Prioridad, ficha.Nombres, ficha.CuotaMensual, ficha.Monto, ficha.ProximoIntento)
            .Should()
            .Be((Prioridad.Caliente, Datos.Nombres, 244.82m, 5000m, null));
        ficha.Factores.Should().Equal("Ya eres socio de la cooperativa.");
        _fichas.Eventos.Should().HaveCount(2);
        _fichas.Eventos.OfType<FichaGenerada>().Single().IdProspecto.Should().Be(evento.IdProspecto);
        _fichas.Eventos.OfType<PrioridadCalculada>().Single().Prioridad.Should().Be(Prioridad.Caliente);
        SinDatosPersonales(_fichas.Eventos);
    }

    [Fact]
    public async Task Sin_criterios_se_entrega_sin_prioridad_y_se_avisa_una_vez()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);

        (await GenerarAsync(evento.IdLead)).Should().BeTrue();
        await RecibirAsync(new CitaReservada(Guid.NewGuid(), evento.IdLead, "LOJA", Datos.Ahora.AddDays(1)));
        (await GenerarAsync(evento.IdLead)).Should().BeTrue();

        _fichas.Filas.Single().Prioridad.Should().BeNull();
        _fichas.Eventos.OfType<PrioridadCalculada>().Should().BeEmpty();
        _fichas
            .Eventos.OfType<EnviarAviso>()
            .Should()
            .ContainSingle()
            .Which.RolDestino.Should()
            .Be(RolColaborador.JefeComercial);
        SinDatosPersonales(_fichas.Eventos);
    }

    [Fact]
    public async Task La_cita_posterior_sube_la_prioridad_y_la_vuelve_a_publicar()
    {
        _reglas.Filas.Add(Datos.Regla());
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        await GenerarAsync(evento.IdLead);
        _fichas.Filas.Single().Prioridad.Should().Be(Prioridad.Tibio);

        await RecibirAsync(new CitaReprogramada(Guid.NewGuid(), evento.IdLead, "LOJA", Datos.Ahora.AddDays(2)));
        await GenerarAsync(evento.IdLead);

        _fichas
            .Eventos.OfType<PrioridadCalculada>()
            .Select(p => p.Prioridad)
            .Should()
            .Equal(Prioridad.Tibio, Prioridad.Caliente);
    }

    [Fact]
    public async Task Sin_consentimiento_no_hay_ficha_ni_eventos()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        _fuentes.Consentimiento = false;

        (await GenerarAsync(evento.IdLead)).Should().BeFalse();

        var ficha = _fichas.Filas.Single();
        (ficha.GeneradaEn, ficha.Nombres, ficha.ProximoIntento).Should().Be((null, null, null));
        _fichas.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("MS04", null)]
    [InlineData("MS05", null)]
    [InlineData("MS06", null)]
    [InlineData("MS07", null)]
    [InlineData(null, "MS04")]
    [InlineData(null, "MS05")]
    public async Task Un_servicio_caido_o_sin_lead_o_prospecto_deja_la_ficha_pendiente(string? caido, string? sinDato)
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        (_fuentes.Caido, _fuentes.SinDato) = (caido, sinDato);

        (await GenerarAsync(evento.IdLead)).Should().BeFalse();
        var ficha = _fichas.Filas.Single();
        ficha.ProximoIntento.Should().Be(Datos.Ahora.AddSeconds(30));
        (await GenerarAsync(evento.IdLead)).Should().BeFalse("aún no toca");

        (_fuentes.Caido, _fuentes.SinDato) = (null, null);
        _reloj.Ahora = Datos.Ahora.AddSeconds(30);
        (await GenerarAsync(evento.IdLead)).Should().BeTrue();
        ficha.Intentos.Should().Be(0);
    }

    [Theory]
    [InlineData("MS06")]
    [InlineData("MS07")]
    public async Task Una_solicitud_o_simulacion_que_no_existe_queda_como_dato_faltante(string servicio)
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        _fuentes.SinDato = servicio;

        (await GenerarAsync(evento.IdLead)).Should().BeTrue();

        var ficha = _fichas.Filas.Single();
        (ficha.Monto is null, ficha.CuotaMensual is null).Should().Be((servicio == "MS06", servicio == "MS07"));
    }

    [Fact]
    public async Task Sin_simulacion_en_el_evento_se_usa_la_elegida_en_la_solicitud()
    {
        var evento = Datos.Precalificado() with { IdSimulacion = null };
        _fuentes.SimulacionElegida = Guid.NewGuid();
        await RecibirAsync(evento);

        await GenerarAsync(evento.IdLead);

        _fuentes.SimulacionesLeidas.Should().Equal(_fuentes.SimulacionElegida!.Value);
    }

    [Fact]
    public async Task Si_otro_escribio_antes_no_salen_eventos()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        _fichas.Choques = 1;

        (await GenerarAsync(evento.IdLead)).Should().BeFalse();

        _fichas.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Un_evento_que_no_se_espera_falla_y_el_asesor_no_marca_pendiente()
    {
        var recibir = () => RecibirAsync(new FichaGenerada(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MICRO"));
        await recibir.Should().ThrowAsync<InvalidOperationException>();
        var lead = Guid.NewGuid();

        await RecibirAsync(new AsesorAsignado(lead, Datos.Jefe, Guid.NewGuid(), Datos.Ahora, Datos.Ahora));

        var ficha = _fichas.Filas.Single();
        (ficha.IdAsesor, ficha.ProximoIntento).Should().Be((Datos.Jefe, null));
    }

    [Fact]
    public async Task El_trabajo_arma_las_pendientes_y_el_fallo_de_una_no_detiene_a_las_demas()
    {
        var primera = Datos.Precalificado();
        var segunda = Datos.Precalificado();
        await RecibirAsync(primera);
        await RecibirAsync(segunda);
        var servicios = new ServiceCollection();
        servicios.AddScoped<IFichaRepositorio>(_ => _fichas);
        servicios.AddScoped<ISincronizacionRepositorio>(_ => new SincronizacionesEnMemoria(_fichas));
        servicios.AddScoped<ICommandHandler<GenerarFichaComando, bool>>(_ => new ManejadorQueFalla(
            primera.IdLead,
            Manejador()
        ));
        await using var proveedor = servicios.BuildServiceProvider();

        var resultado = await new GenerarPendientesManejador(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            _reloj,
            NullLogger<GenerarPendientesManejador>.Instance
        ).HandleAsync(new(), Cancelacion);

        resultado.Valor.Should().Be(1);
        _fichas.Filas.Single(f => f.IdLead == segunda.IdLead).GeneradaEn.Should().NotBeNull();
    }

    [Fact]
    public async Task La_ficha_la_ve_el_jefe_o_su_asesor_y_solo_armada()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        var consulta = new ObtenerFichaManejador(_fichas);
        (await consulta.HandleAsync(new(evento.IdLead, null), Cancelacion))
            .Error.Codigo.Should()
            .Be("MS11.FICHA_NO_ENCONTRADA");
        await GenerarAsync(evento.IdLead);
        var asesor = Guid.NewGuid();
        (await consulta.HandleAsync(new(evento.IdLead, asesor), Cancelacion)).Fallo.Should().BeTrue();
        await RecibirAsync(new AsesorAsignado(evento.IdLead, asesor, Guid.NewGuid(), Datos.Ahora, Datos.Ahora));

        var suya = await consulta.HandleAsync(new(evento.IdLead, asesor), Cancelacion);
        var deJefe = await consulta.HandleAsync(new(evento.IdLead, null), Cancelacion);
        var ajena = await consulta.HandleAsync(new(evento.IdLead, Guid.NewGuid()), Cancelacion);

        suya.Valor.Cedula.Should().Be(Datos.Cedula);
        deJefe.Exito.Should().BeTrue();
        ajena.Error.Codigo.Should().Be("MS11.FICHA_NO_ENCONTRADA");
        (await consulta.HandleAsync(new(Guid.NewGuid(), null), Cancelacion)).Fallo.Should().BeTrue();
    }

    [Fact]
    public async Task Publicar_criterios_es_idempotente_y_deja_una_sola_vigente()
    {
        var id = Guid.NewGuid();
        var primera = await PublicarAsync(id, Datos.Criterios());
        var repetida = await PublicarAsync(id, Datos.Criterios());
        var otros = await PublicarAsync(id, Datos.Criterios(reactivaciones: "3"));
        var segunda = await PublicarAsync(Guid.NewGuid(), Datos.Criterios(reactivaciones: "3"));

        repetida.Valor.Should().BeEquivalentTo(primera.Valor);
        otros.Error.Codigo.Should().Be("MS11.REGLA_EXISTENTE");
        segunda.Valor.Version.Should().Be("v2");
        _reglas.Filas.Where(r => r.Vigente).Should().ContainSingle();
        var vigente = await new ObtenerReglaVigenteManejador(_reglas).HandleAsync(new(), Cancelacion);
        vigente.Valor.Parametros["maxReactivaciones"].Should().Be("3");
    }

    [Fact]
    public async Task Publicar_sin_colaborador_o_con_choques_persistentes_falla()
    {
        var sinSub = await PublicarAsync(Guid.NewGuid(), Datos.Criterios(), Guid.Empty);
        _reglas.Choques = 3;
        var chocan = await PublicarAsync(Guid.NewGuid(), Datos.Criterios());
        var sinRegla = await new ObtenerReglaVigenteManejador(_reglas).HandleAsync(new(), Cancelacion);

        sinSub.Error.Tipo.Should().Be(TipoError.Prohibido);
        chocan.Error.Codigo.Should().Be("MS11.REGLA_CAMBIO");
        sinRegla.Error.Codigo.Should().Be("MS11.SIN_REGLA");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void El_validador_exige_identificador_y_criterios(bool sinId, bool sinParametros)
    {
        var peticion = new PublicarReglaPeticion(
            sinId ? Guid.Empty : Guid.NewGuid(),
            sinParametros ? null : Datos.Criterios()
        );

        new PublicarReglaValidador().Validate(peticion).IsValid.Should().BeFalse();
    }

    private static void SinDatosPersonales(IEnumerable<IntegrationEvent> eventos)
    {
        var json = string.Concat(eventos.Select(e => JsonSerializer.Serialize(e, e.GetType())));
        Datos.Personales.Should().NotContain(d => json.Contains(d, StringComparison.Ordinal));
    }

    private async Task RecibirAsync(IntegrationEvent evento)
    {
        await new RecibirEventoManejador(_fichas, _reloj).HandleAsync(new(evento), Cancelacion);
        await _fichas.GuardarAsync(Cancelacion);
    }

    private GenerarFichaManejador Manejador() =>
        new(
            _fichas,
            _reglas,
            _fuentes,
            _fuentes,
            _fuentes,
            _fuentes,
            new SincronizacionesEnMemoria(_fichas),
            _fichas,
            _reloj,
            Datos.Cifrador(),
            NullLogger<GenerarFichaManejador>.Instance
        );

    private async Task<bool> GenerarAsync(Guid lead) => (await Manejador().HandleAsync(new(lead), Cancelacion)).Valor;

    private Task<Result<Dtos.V1.ReglaDto>> PublicarAsync(
        Guid id,
        Dictionary<string, string> criterios,
        Guid? colaborador = null
    ) =>
        new PublicarReglaManejador(_reglas, _reloj).HandleAsync(
            new(new(id, criterios), colaborador ?? Datos.Jefe),
            Cancelacion
        );

    private sealed class ManejadorQueFalla(Guid falla, GenerarFichaManejador real)
        : ICommandHandler<GenerarFichaComando, bool>
    {
        public Task<Result<bool>> HandleAsync(GenerarFichaComando comando, CancellationToken cancelacion) =>
            comando.IdLead == falla
                ? throw new InvalidOperationException("Falla de prueba.")
                : real.HandleAsync(comando, cancelacion);
    }
}

public class ClientesHttpTests
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Un_404_es_null_y_cualquier_otro_fallo_es_no_disponible_sin_datos()
    {
        using var noEsta = Cliente(HttpStatusCode.NotFound, string.Empty);
        using var roto = Cliente(HttpStatusCode.InternalServerError, Datos.Cedula);
        using var vacio = Cliente(HttpStatusCode.OK, "null");
        using var sinConsentimiento = Cliente(HttpStatusCode.OK, "{\"condicionSocio\":\"SOCIO\"}");

        (await new Shared.Clients.LeadsHttp(noEsta).ObtenerAsync(Guid.NewGuid(), Cancelacion)).Should().BeNull();
        foreach (var cliente in new[] { roto, vacio })
        {
            var leer = () => new Shared.Clients.SolicitudesHttp(cliente).ObtenerAsync(Guid.NewGuid(), Cancelacion);
            (await leer.Should().ThrowAsync<DependenciaNoDisponibleException>())
                .Which.Message.Should()
                .NotContain(Datos.Cedula);
        }

        var prospecto = () =>
            new Shared.Clients.ProspectosHttp(sinConsentimiento).ObtenerAsync(Guid.NewGuid(), Cancelacion);
        await prospecto.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private static HttpClient Cliente(HttpStatusCode estado, string cuerpo) =>
        new(new Respuesta(estado, cuerpo)) { BaseAddress = new Uri("http://prueba") };

    private sealed class Respuesta(HttpStatusCode estado, string cuerpo) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(estado)
                {
                    Content = new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json"),
                }
            );
    }
}
