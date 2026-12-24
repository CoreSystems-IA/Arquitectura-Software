using System.Text.Json;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Features.PrecalificarLead.V1;
using July.Services.Leads.Features.RegistrarLead.V1;
using July.Services.Leads.Models;
using July.Services.Leads.TestShared;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using Microsoft.Extensions.Logging.Abstractions;

namespace July.Services.Leads.UnitTests;

public class ManejadoresTests
{
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RepositorioEnMemoria _repositorio;

    public ManejadoresTests() => _repositorio = new(_publicador);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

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

    [Fact]
    public async Task Una_precalificacion_tardia_no_cambia_ni_publica()
    {
        var lead = Datos.EnEstado(EstadoLead.Asignado);
        _repositorio.Leads.Add(lead);

        var resultado = await PrecalificarAsync(lead.IdLead, ResultadoPrecalificacion.Apto);

        resultado.Valor.Should().BeFalse();
        lead.Estado.Should().Be(EstadoLead.Asignado);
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

    private static RegistrarLeadComando Comando() => new(Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, Datos.Necesidad);

    private Task<Result<LeadDto>> RegistrarAsync(RegistrarLeadComando comando) =>
        new RegistrarLeadManejador(_repositorio, _publicador).HandleAsync(comando, Cancelacion);

    private Task<Result<bool>> PrecalificarAsync(Guid id, ResultadoPrecalificacion resultado) =>
        new PrecalificarLeadManejador(
            _repositorio,
            _publicador,
            NullLogger<PrecalificarLeadManejador>.Instance
        ).HandleAsync(new(id, resultado), Cancelacion);
}
