using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Features.CerrarLead.V1;
using July.Services.Leads.Features.RegistrarDecision.V1;
using July.Services.Leads.Models;
using July.Services.Leads.TestShared;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;

namespace July.Services.Leads.UnitTests;

/// <summary>SCRUM-46, CU-08 flujo 3, pasos 50 a 52.</summary>
public class CierreTests
{
    private static readonly Guid Asesor = new("33333333-3333-3333-3333-333333333333");

    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RepositorioEnMemoria _repositorio;

    public CierreTests() => _repositorio = new(_publicador);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cierra_como_perdido_con_motivo_que_no_sale_en_el_evento()
    {
        var lead = Sembrar(EstadoLead.EnGestion);

        var cerrado = await CerrarAsync(lead.IdLead, EstadoLead.Perdido, "  Eligió otra entidad  ");
        var repetido = await CerrarAsync(lead.IdLead, EstadoLead.Perdido, "Eligió otra entidad");

        cerrado.Valor.MotivoCierre.Should().Be("Eligió otra entidad");
        repetido.Exito.Should().BeTrue();
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<LeadCerrado>().Which;
        (evento.IdAsesor, evento.Estado).Should().Be((Asesor, EstadoLead.Perdido));
        System.Text.Json.JsonSerializer.Serialize(evento).Should().NotContain("entidad");
    }

    [Theory]
    [InlineData(EstadoLead.Perdido, "Eligió otra entidad")]
    [InlineData(EstadoLead.Desembolsado, "Otro motivo")]
    public async Task Cambiar_un_cierre_es_409(EstadoLead estado, string motivo)
    {
        var lead = Sembrar(EstadoLead.EnGestion);
        await CerrarAsync(lead.IdLead, EstadoLead.Desembolsado, null);

        (await CerrarAsync(lead.IdLead, estado, motivo)).Error.Codigo.Should().Be("MS05.LEAD_CERRADO");
        _publicador.Eventos.Should().ContainSingle();
    }

    [Theory]
    [InlineData(EstadoLead.Nuevo)]
    [InlineData(EstadoLead.EnCaptura)]
    [InlineData(EstadoLead.Precalificado)]
    [InlineData(EstadoLead.Asignado)]
    public async Task Solo_se_cierra_en_gestion(EstadoLead estado)
    {
        var lead = Sembrar(estado);

        (await CerrarAsync(lead.IdLead, EstadoLead.Desembolsado, null))
            .Error.Codigo.Should()
            .Be("MS05.LEAD_NO_CERRABLE");
        var cerrar = () => lead.ActualizarEstado(EstadoLead.Desembolsado, null);
        cerrar.Should().Throw<InvalidOperationException>();
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task El_de_otro_asesor_o_el_que_no_existe_es_404()
    {
        var lead = Sembrar(EstadoLead.EnGestion);

        (await CerrarAsync(lead.IdLead, EstadoLead.Desembolsado, null, Guid.NewGuid()))
            .Error.Tipo.Should()
            .Be(TipoError.NoEncontrado);
        (await CerrarAsync(Guid.NewGuid(), EstadoLead.Desembolsado, null))
            .Error.Tipo.Should()
            .Be(TipoError.NoEncontrado);
    }

    [Fact]
    public async Task Un_choque_se_reintenta_y_tres_dan_409()
    {
        var lead = Sembrar(EstadoLead.EnGestion);
        _repositorio.CambiosQueChocan = 3;
        (await CerrarAsync(lead.IdLead, EstadoLead.Desembolsado, null)).Fallo.Should().BeTrue();

        _repositorio.CambiosQueChocan = 1;
        (await CerrarAsync(lead.IdLead, EstadoLead.Desembolsado, null)).Exito.Should().BeTrue();
        lead.Estado.Should().Be(EstadoLead.Desembolsado);
    }

    [Fact]
    public void El_modelo_solo_admite_estados_finales_y_perdido_con_motivo()
    {
        var lead = Sembrar(EstadoLead.EnGestion);

        var otro = () => lead.ActualizarEstado(EstadoLead.Asignado, null);
        var sinMotivo = () => lead.ActualizarEstado(EstadoLead.Perdido, " ");
        var largo = () => lead.ActualizarEstado(EstadoLead.Perdido, new string('a', 301));

        otro.Should().Throw<ArgumentOutOfRangeException>();
        sinMotivo.Should().Throw<ArgumentException>();
        largo.Should().Throw<ArgumentOutOfRangeException>();
        lead.Estado.Should().Be(EstadoLead.EnGestion);
    }

    [Theory]
    [InlineData("DESEMBOLSADO", null, true)]
    [InlineData("PERDIDO", "Sin ingresos", true)]
    [InlineData("PERDIDO", " ", false)]
    [InlineData("ASIGNADO", null, false)]
    [InlineData(null, null, false)]
    public void El_validador_pide_estado_final_y_motivo_en_perdido(string? estado, string? motivo, bool vale) =>
        new CerrarLeadValidador().Validate(new CerrarLeadPeticion(estado, motivo)).IsValid.Should().Be(vale);

    [Fact]
    public async Task Sin_la_aprobacion_del_Comite_no_se_desembolsa()
    {
        var lead = Sembrar(EstadoLead.EnGestion, aprobada: false);
        var manejador = new RegistrarResolucionManejador(_repositorio);
        Task<Result<bool>> ResolverAsync(Guid id, EstadoSolicitud estado) =>
            manejador.HandleAsync(new(new(Guid.NewGuid(), id, estado, Guid.NewGuid())), Cancelacion);
        async Task SigueSinAprobarAsync()
        {
            (await CerrarAsync(lead.IdLead, EstadoLead.Desembolsado, null))
                .Error.Codigo.Should()
                .Be("MS05.SOLICITUD_NO_APROBADA");
            FluentActions
                .Invoking(() => lead.ActualizarEstado(EstadoLead.Desembolsado, null))
                .Should()
                .Throw<InvalidOperationException>();
            _publicador.Eventos.Should().BeEmpty();
        }

        await SigueSinAprobarAsync();
        (await ResolverAsync(lead.IdLead, EstadoSolicitud.Negada)).Valor.Should().BeFalse();
        await SigueSinAprobarAsync();
        (await ResolverAsync(lead.IdLead, EstadoSolicitud.Aprobada)).Valor.Should().BeTrue();
        (await ResolverAsync(lead.IdLead, EstadoSolicitud.Aprobada)).Valor.Should().BeFalse();
        (await ResolverAsync(Guid.NewGuid(), EstadoSolicitud.Aprobada)).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await CerrarAsync(lead.IdLead, EstadoLead.Desembolsado, null)).Exito.Should().BeTrue();
    }

    [Fact]
    public async Task Perdido_no_necesita_la_aprobacion()
    {
        var lead = Sembrar(EstadoLead.EnGestion, aprobada: false);

        (await CerrarAsync(lead.IdLead, EstadoLead.Perdido, "Sin ingresos")).Exito.Should().BeTrue();
    }

    private Lead Sembrar(EstadoLead estado, bool aprobada = true)
    {
        var lead = Datos.EnEstado(estado);
        if (aprobada)
        {
            lead.RegistrarAprobacion();
        }

        typeof(Lead).GetProperty(nameof(Lead.IdAsesor))!.SetValue(lead, Asesor);
        _repositorio.Leads.Add(lead);
        return lead;
    }

    private Task<Result<LeadDetalleDto>> CerrarAsync(
        Guid lead,
        EstadoLead estado,
        string? motivo,
        Guid? asesor = null
    ) =>
        new CerrarLeadManejador(_repositorio, _publicador, TimeProvider.System).HandleAsync(
            new(lead, asesor ?? Asesor, estado, motivo),
            Cancelacion
        );
}
