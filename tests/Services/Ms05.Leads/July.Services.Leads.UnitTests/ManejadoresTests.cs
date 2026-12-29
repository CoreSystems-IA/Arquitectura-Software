using System.Text.Json;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Features.ConsultarLeads.V1;
using July.Services.Leads.Features.ElegirLinea.V1;
using July.Services.Leads.Features.IniciarCaptura.V1;
using July.Services.Leads.Features.PrecalificarLead.V1;
using July.Services.Leads.Features.RegistrarDecision.V1;
using July.Services.Leads.Features.RegistrarLead.V1;
using July.Services.Leads.Models;
using July.Services.Leads.TestShared;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Precalificacion;
using Microsoft.Extensions.Logging.Abstractions;

namespace July.Services.Leads.UnitTests;

public class ManejadoresTests
{
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RepositorioEnMemoria _repositorio;
    private readonly CatalogoFalso _catalogo = new();

    public ManejadoresTests() => _repositorio = new(_publicador);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Paso_2_la_captura_guarda_una_vez_y_repetir_no_cambia_nada()
    {
        var id = (await RegistrarAsync(Comando())).Valor.IdLead;

        var primero = await CapturarAsync(id);
        var segundo = await CapturarAsync(id);

        primero.Valor.Estado.Should().Be(EstadoLead.EnCaptura);
        segundo.Valor.Should().Be(primero.Valor);
        _repositorio.Guardados.Should().Be(2);
        _publicador.Eventos.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(3, "MS05.LEAD_CAMBIO")]
    public async Task Si_la_captura_pierde_la_carrera_se_relee(int choques, string? codigo)
    {
        var id = (await RegistrarAsync(Comando())).Valor.IdLead;
        _repositorio.CambiosQueChocan = choques;

        var resultado = await CapturarAsync(id);

        (resultado.Exito ? null : resultado.Error.Codigo).Should().Be(codigo);
    }

    [Fact]
    public async Task La_captura_o_la_linea_de_un_lead_que_no_existe_es_404()
    {
        (await CapturarAsync(Guid.NewGuid())).Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
        (await ElegirAsync(Guid.NewGuid(), "CONSUMO")).Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
    }

    [Theory]
    [InlineData("CONSUMO", false, null)]
    [InlineData("NADA", false, "MS05.LINEA_NO_VIGENTE")]
    [InlineData("CONSUMO", true, "MS05.CATALOGO_NO_DISPONIBLE")]
    public async Task Paso_58_y_A8_elegir_la_linea_pregunta_a_MS08(string linea, bool caido, string? codigo)
    {
        var id = (await RegistrarAsync(Comando())).Valor.IdLead;
        _catalogo.Falla = caido ? new HttpRequestException("caído") : null;

        var resultado = await ElegirAsync(id, linea);

        (resultado.Exito ? null : resultado.Error.Codigo).Should().Be(codigo);
        _repositorio.Leads.Single().LineaCodigo.Should().Be(codigo is null ? linea : Datos.Linea);
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(3, "MS05.LEAD_CAMBIO")]
    public async Task Si_elegir_la_linea_pierde_la_carrera_se_relee(int choques, string? codigo)
    {
        var id = (await RegistrarAsync(Comando())).Valor.IdLead;
        _repositorio.CambiosQueChocan = choques;

        var resultado = await ElegirAsync(id, "CONSUMO");

        (resultado.Exito ? null : resultado.Error.Codigo).Should().Be(codigo);
    }

    [Fact]
    public async Task Un_lead_ya_asignado_no_cambia_de_linea()
    {
        var lead = Datos.EnEstado(EstadoLead.Asignado);
        _repositorio.Leads.Add(lead);

        (await ElegirAsync(lead.IdLead, "CONSUMO")).Error.Codigo.Should().Be("MS05.LEAD_NO_EDITABLE");
    }

    [Theory]
    [InlineData("MICRO", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("LLLLLLLLLLLLLLLLLLLLL", false)]
    public void El_validador_de_la_linea(string? linea, bool valida) =>
        new ElegirLineaValidador().Validate(new ElegirLineaPeticion(linea)).IsValid.Should().Be(valida);

    [Fact]
    public async Task Paso_32_y_33_registra_el_lead_publica_LeadRegistrado_y_devuelve_el_numero()
    {
        var comando = Comando();

        var resultado = await RegistrarAsync(comando);

        var lead = _repositorio.Leads.Should().ContainSingle().Which;
        resultado.Valor.Should().Be(new LeadDto(lead.IdLead, lead.NumeroSeguimiento, EstadoLead.Nuevo));
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<LeadRegistrado>().Which;
        (evento.IdLead, evento.IdProspecto, evento.IdConversacion, evento.Linea, evento.Estado)
            .Should()
            .Be((lead.IdLead, comando.IdProspecto, comando.IdConversacion, Datos.Linea, EstadoLead.Nuevo));
        JsonSerializer.Serialize(evento).Should().NotContain(Datos.Necesidad).And.NotContain(lead.NumeroSeguimiento);
    }

    [Fact]
    public async Task Repetir_la_conversacion_devuelve_el_mismo_lead_sin_publicar_de_nuevo()
    {
        var comando = Comando();
        var primero = await RegistrarAsync(comando);

        var segundo = await RegistrarAsync(comando with { Necesidad = "Otra cosa" });

        segundo.Valor.Should().Be(primero.Valor);
        _repositorio.Guardados.Should().Be(1);
        _publicador.Eventos.Should().HaveCount(1);
    }

    [Fact]
    public async Task La_conversacion_de_otro_prospecto_es_un_conflicto()
    {
        var comando = Comando();
        await RegistrarAsync(comando);

        var otro = await RegistrarAsync(comando with { IdProspecto = Guid.NewGuid() });

        otro.Error.Codigo.Should().Be("MS05.CONVERSACION_DE_OTRO_PROSPECTO");
        otro.Error.Tipo.Should().Be(TipoError.Conflicto);
        _publicador.Eventos.Should().HaveCount(1);
    }

    [Fact]
    public async Task Si_otra_peticion_gana_al_guardar_devuelve_su_lead()
    {
        var comando = Comando();
        var ganador = Datos.Lead(comando.IdProspecto, comando.IdConversacion);
        _repositorio.Choques.Enqueue(_ => _repositorio.Leads.Add(ganador));

        var resultado = await RegistrarAsync(comando);

        resultado.Valor.IdLead.Should().Be(ganador.IdLead);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Si_el_numero_de_seguimiento_choca_reintenta_con_otro()
    {
        _repositorio.Choques.Enqueue(_ => { });

        var resultado = await RegistrarAsync(Comando());

        resultado.Valor.NumeroSeguimiento.Should().NotBe(_repositorio.NumerosRechazados.Single());
        _repositorio.Leads.Should().HaveCount(1);
        _publicador.Eventos.Should().HaveCount(1);
    }

    [Fact]
    public async Task Tras_tres_choques_se_rinde()
    {
        for (var i = 0; i < 3; i++)
        {
            _repositorio.Choques.Enqueue(_ => { });
        }

        var registrar = () => RegistrarAsync(Comando());

        await registrar.Should().ThrowAsync<InvalidOperationException>();
        _repositorio.NumerosRechazados.Should().HaveCount(3).And.OnlyHaveUniqueItems();
        _publicador.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(ResultadoPrecalificacion.Apto)]
    [InlineData(ResultadoPrecalificacion.NoApto)]
    [InlineData(ResultadoPrecalificacion.ARevisar)]
    public async Task Paso_68_precalifica_y_publica_LeadPrecalificado_sin_guardar(ResultadoPrecalificacion dado)
    {
        var lead = Datos.Lead();
        _repositorio.Leads.Add(lead);

        var resultado = await PrecalificarAsync(lead.IdLead, dado);

        resultado.Valor.Should().BeTrue();
        lead.Estado.Should().Be(EstadoLead.Precalificado);
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<LeadPrecalificado>().Which;
        (evento.IdLead, evento.IdProspecto, evento.IdConversacion, evento.Linea, evento.Resultado)
            .Should()
            .Be((lead.IdLead, lead.IdProspecto, lead.IdConversacion, lead.LineaCodigo, dado));
        _repositorio.Guardados.Should().Be(0);
    }

    [Theory]
    [InlineData(EstadoLead.Asignado)]
    [InlineData(EstadoLead.EnGestion)]
    public async Task Tras_la_asignacion_publica_LeadPrecalificado_sin_cambiar_el_estado(EstadoLead estado)
    {
        var lead = Datos.EnEstado(estado);
        _repositorio.Leads.Add(lead);

        var resultado = await PrecalificarAsync(lead.IdLead, ResultadoPrecalificacion.Apto);

        resultado.Valor.Should().BeTrue();
        lead.Estado.Should().Be(estado);
        _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<LeadPrecalificado>();
    }

    [Fact]
    public async Task Una_precalificacion_tardia_no_cambia_ni_publica()
    {
        var lead = Datos.EnEstado(EstadoLead.Perdido);
        _repositorio.Leads.Add(lead);

        var resultado = await PrecalificarAsync(lead.IdLead, ResultadoPrecalificacion.Apto);

        resultado.Valor.Should().BeFalse();
        lead.Estado.Should().Be(EstadoLead.Perdido);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Precalificar_un_lead_que_no_existe_es_un_error()
    {
        var resultado = await PrecalificarAsync(Guid.NewGuid(), ResultadoPrecalificacion.Apto);

        resultado.Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
        _publicador.Eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, true, 1, 1, null)]
    [InlineData(true, true, Lead.LargoLinea, Lead.LargoNecesidad, null)]
    [InlineData(false, true, 1, 1, "IdProspecto")]
    [InlineData(true, false, 1, 1, "IdConversacion")]
    [InlineData(true, true, 0, 1, "Linea")]
    [InlineData(true, true, Lead.LargoLinea + 1, 1, "Linea")]
    [InlineData(true, true, 1, 0, "Necesidad")]
    [InlineData(true, true, 1, Lead.LargoNecesidad + 1, "Necesidad")]
    public void El_validador_de_registro(bool prospecto, bool conversacion, int linea, int necesidad, string? campo)
    {
        var resultado = new RegistrarLeadValidador().Validate(
            new RegistrarLeadComando(
                prospecto ? Guid.NewGuid() : Guid.Empty,
                conversacion ? Guid.NewGuid() : Guid.Empty,
                new string('L', linea),
                new string('n', necesidad)
            )
        );

        resultado.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo(campo is null ? [] : new[] { campo });
    }

    [Fact]
    public async Task La_precalificacion_pasa_a_LeadPrecalificado_lo_que_dio_MS09()
    {
        var lead = Datos.Lead();
        _repositorio.Leads.Add(lead);
        var detalle = new PrecalificacionEmitida(lead.IdLead, Guid.NewGuid(), ResultadoPrecalificacion.ARevisar, "v4")
        {
            IdSimulacion = Guid.NewGuid(),
            CapacidadPago = 210m,
            ResultadoCondicionado = true,
            Factores = ["Uno"],
            NumeroCasoRevision = "REV-1",
        };

        await new PrecalificarLeadManejador(
            _repositorio,
            _publicador,
            NullLogger<PrecalificarLeadManejador>.Instance
        ).HandleAsync(new(lead.IdLead, detalle.Resultado, detalle), Cancelacion);

        var evento = (LeadPrecalificado)_publicador.Eventos.Single();
        (evento.IdSolicitud, evento.IdSimulacion, evento.CapacidadPago, evento.ResultadoCondicionado)
            .Should()
            .Be((detalle.IdSolicitud, detalle.IdSimulacion, 210m, true));
        (evento.NumeroCasoRevision, evento.VersionReglas).Should().Be(("REV-1", "v4"));
        evento.Factores.Should().Equal("Uno");
    }

    [Fact]
    public async Task Las_decisiones_de_MS11_y_MS12_se_guardan_en_el_lead()
    {
        var lead = Datos.Lead();
        _repositorio.Leads.Add(lead);
        var prioridad = new RegistrarPrioridadManejador(_repositorio);
        var asesor = new RegistrarAsesorManejador(_repositorio, _publicador);
        var evento = new PrioridadCalculada(lead.IdLead, Prioridad.Tibio, Guid.NewGuid());
        var asignado = new AsesorAsignado(
            lead.IdLead,
            Guid.NewGuid(),
            Guid.NewGuid(),
            evento.OcurridoEn,
            evento.OcurridoEn
        );

        (await prioridad.HandleAsync(new(evento), Cancelacion)).Valor.Should().BeTrue();
        (await prioridad.HandleAsync(new(evento), Cancelacion)).Valor.Should().BeFalse();
        (await asesor.HandleAsync(new(asignado), Cancelacion)).Valor.Should().BeTrue();
        (await prioridad.HandleAsync(new(evento with { IdLead = Guid.NewGuid() }), Cancelacion))
            .Fallo.Should()
            .BeTrue();
        (await asesor.HandleAsync(new(asignado with { IdLead = Guid.NewGuid() }), Cancelacion)).Fallo.Should().BeTrue();

        (lead.Prioridad, lead.IdAsesor).Should().Be((Prioridad.Tibio, (Guid?)asignado.IdAsesor));
        _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<LeadAsignado>();
    }

    [Fact]
    public async Task La_aceptacion_deja_el_lead_en_gestion_aunque_llegue_antes_que_la_asignacion()
    {
        var lead = Datos.Lead();
        _repositorio.Leads.Add(lead);
        var (asesor, regla, fecha) = (Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        var aceptar = new RegistrarAceptacionManejador(_repositorio, _publicador);
        var asignar = new RegistrarAsesorManejador(_repositorio, _publicador);
        var aceptada = new AsignacionAceptada(lead.IdLead, lead.IdConversacion, asesor)
        {
            FechaAsignacion = fecha,
            IdRegla = regla,
        };

        (await aceptar.HandleAsync(new(aceptada), Cancelacion)).Valor.Should().BeTrue();
        (await asignar.HandleAsync(new(new(lead.IdLead, asesor, regla, fecha, fecha)), Cancelacion))
            .Valor.Should()
            .BeFalse();

        (lead.Estado, lead.IdAsesor, lead.IdReglaEnrutamiento)
            .Should()
            .Be((EstadoLead.EnGestion, (Guid?)asesor, (Guid?)regla));
        _publicador.Eventos.OfType<LeadAsignado>().Should().ContainSingle();
        (await aceptar.HandleAsync(new(aceptada with { IdLead = Guid.NewGuid() }), Cancelacion))
            .Fallo.Should()
            .BeTrue();
    }

    [Fact]
    public async Task Tras_reasignar_los_eventos_viejos_no_devuelven_el_lead_atras()
    {
        var lead = Datos.Lead();
        _repositorio.Leads.Add(lead);
        var (anterior, nuevo, fecha) = (Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        lead.RegistrarAsesor(nuevo, Guid.NewGuid(), fecha);
        var aceptar = new RegistrarAceptacionManejador(_repositorio, _publicador);
        var vieja = new AsignacionAceptada(lead.IdLead, lead.IdConversacion, anterior)
        {
            FechaAsignacion = fecha.AddHours(-1),
            IdRegla = Guid.NewGuid(),
        };
        // Sin fecha (mensaje anterior a la ampliación): solo vale si es el asesor guardado.
        var sinFecha = new AsignacionAceptada(lead.IdLead, lead.IdConversacion, anterior);

        (await aceptar.HandleAsync(new(vieja), Cancelacion)).Valor.Should().BeFalse();
        (await aceptar.HandleAsync(new(sinFecha), Cancelacion)).Valor.Should().BeFalse();

        (lead.Estado, lead.IdAsesor).Should().Be((EstadoLead.Asignado, (Guid?)nuevo));
        (await aceptar.HandleAsync(new(sinFecha with { IdAsesor = nuevo }), Cancelacion)).Valor.Should().BeTrue();
        lead.Estado.Should().Be(EstadoLead.EnGestion);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task El_idCRM_de_MS11_se_guarda_salvo_que_sea_de_otro_lead()
    {
        var lead = Datos.Lead();
        _repositorio.Leads.Add(lead);
        var manejador = new RegistrarCrmManejador(_repositorio);
        var evento = new LeadSincronizado(
            lead.IdLead,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "MICRO",
            EstadoLead.Precalificado
        );
        var conId = evento with { IdCrm = "CRM-1" };

        (await manejador.HandleAsync(new(evento), Cancelacion)).Valor.Should().BeFalse();
        (await manejador.HandleAsync(new(conId), Cancelacion)).Valor.Should().BeTrue();
        (await manejador.HandleAsync(new(conId with { IdLead = Guid.NewGuid() }), Cancelacion)).Fallo.Should().BeTrue();

        lead.IdCrm.Should().Be("CRM-1");
    }

    [Fact]
    public async Task Las_consultas_limitan_al_asesor_y_paginan_de_100_en_100()
    {
        var asesor = Guid.NewGuid();
        var leads = Enumerable.Range(0, 101).Select(_ => Datos.Lead()).ToList();
        leads[0].RegistrarAsesor(asesor, Guid.NewGuid(), DateTimeOffset.UtcNow);
        _repositorio.Leads.AddRange(leads);
        var obtener = new ObtenerLeadManejador(_repositorio);

        var pagina = await new ListarLeadsManejador(_repositorio).HandleAsync(new(null, null, null), Cancelacion);
        var suyos = await new ListarLeadsManejador(_repositorio).HandleAsync(new(null, asesor, null), Cancelacion);

        pagina.Valor.Should().HaveCount(100);
        suyos.Valor.Should().ContainSingle();
        (await obtener.HandleAsync(new(leads[0].IdLead, asesor), Cancelacion)).Exito.Should().BeTrue();
        (await obtener.HandleAsync(new(leads[1].IdLead, asesor), Cancelacion)).Fallo.Should().BeTrue();
        (await obtener.HandleAsync(new(leads[1].IdLead, null), Cancelacion)).Exito.Should().BeTrue();
        (await obtener.HandleAsync(new(Guid.NewGuid(), null), Cancelacion)).Fallo.Should().BeTrue();
    }

    private static RegistrarLeadComando Comando() => new(Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, Datos.Necesidad);

    private Task<Result<LeadDto>> RegistrarAsync(RegistrarLeadComando comando) =>
        new RegistrarLeadManejador(_repositorio, _publicador).HandleAsync(comando, Cancelacion);

    private Task<Result<bool>> PrecalificarAsync(Guid id, ResultadoPrecalificacion resultado) =>
        new PrecalificarLeadManejador(
            _repositorio,
            _publicador,
            NullLogger<PrecalificarLeadManejador>.Instance
        ).HandleAsync(new(id, resultado), Cancelacion);

    private Task<Result<LeadDto>> CapturarAsync(Guid id) =>
        new IniciarCapturaManejador(_repositorio).HandleAsync(new(id), Cancelacion);

    private Task<Result<LeadDto>> ElegirAsync(Guid id, string linea) =>
        new ElegirLineaManejador(_repositorio, _catalogo, NullLogger<ElegirLineaManejador>.Instance).HandleAsync(
            new(id, linea),
            Cancelacion
        );
}
