using July.Services.Leads.Models;
using July.Services.Leads.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Leads.UnitTests;

public class LeadTests
{
    [Fact]
    public void Paso_32_el_lead_nace_NUEVO_con_su_linea_y_necesidad()
    {
        var prospecto = Guid.NewGuid();
        var conversacion = Guid.NewGuid();

        var lead = Lead.Registrar(prospecto, conversacion, "MICRO", "Capital");

        lead.IdLead.Should().NotBeEmpty();
        lead.IdProspecto.Should().Be(prospecto);
        lead.IdConversacion.Should().Be(conversacion);
        lead.LineaCodigo.Should().Be("MICRO");
        lead.Necesidad.Should().Be("Capital");
        lead.Estado.Should().Be(EstadoLead.Nuevo);
        lead.FechaRegistro.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Paso_33_el_numero_de_seguimiento_no_tiene_caracteres_ambiguos_ni_se_repite()
    {
        var numeros = Enumerable.Range(0, 1000).Select(_ => Datos.Lead().NumeroSeguimiento).ToList();

        numeros.Should().AllSatisfy(n => n.Should().MatchRegex("^PJL-[2-9A-HJKMNP-Z]{8}$"));
        numeros.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Registrar_admite_los_largos_maximos()
    {
        var lead = Lead.Registrar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new string('L', Lead.LargoLinea),
            new string('n', Lead.LargoNecesidad)
        );

        lead.Necesidad.Should().HaveLength(Lead.LargoNecesidad);
    }

    [Theory]
    [InlineData(false, true, 5, 5)]
    [InlineData(true, false, 5, 5)]
    [InlineData(true, true, 0, 5)]
    [InlineData(true, true, Lead.LargoLinea + 1, 5)]
    [InlineData(true, true, 5, 0)]
    [InlineData(true, true, 5, Lead.LargoNecesidad + 1)]
    public void Registrar_rechaza_datos_no_validos(bool prospecto, bool conversacion, int linea, int necesidad)
    {
        var registrar = () =>
            Lead.Registrar(
                prospecto ? Guid.NewGuid() : Guid.Empty,
                conversacion ? Guid.NewGuid() : Guid.Empty,
                new string('L', linea),
                new string('n', necesidad)
            );

        registrar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(EstadoLead.Nuevo)]
    [InlineData(EstadoLead.EnCaptura)]
    [InlineData(EstadoLead.Precalificado)]
    public void Paso_68_pasa_a_PRECALIFICADO(EstadoLead estado)
    {
        var lead = Datos.EnEstado(estado);

        lead.Precalificar().Should().BeTrue();
        lead.Estado.Should().Be(EstadoLead.Precalificado);
    }

    [Fact]
    public void Paso_33e_un_intento_repetido_o_viejo_no_suma()
    {
        var lead = Datos.Lead();

        lead.Reactivar(1).Should().BeTrue();
        lead.Reactivar(1).Should().BeFalse();
        lead.Reactivar(2).Should().BeTrue();
        lead.Reactivar(1).Should().BeFalse();
        lead.IntentosReactivacion.Should().Be(2);
    }

    [Theory]
    [InlineData(EstadoLead.Asignado)]
    [InlineData(EstadoLead.EnGestion)]
    public void Un_lead_asignado_admite_otra_simulacion_sin_retroceder(EstadoLead estado)
    {
        var lead = Datos.EnEstado(estado);

        lead.Precalificar().Should().BeTrue();
        lead.Estado.Should().Be(estado);
    }

    [Theory]
    [InlineData(EstadoLead.Desembolsado)]
    [InlineData(EstadoLead.Perdido)]
    public void Un_lead_cerrado_no_se_precalifica(EstadoLead estado)
    {
        var lead = Datos.EnEstado(estado);

        lead.Precalificar().Should().BeFalse();
        lead.Estado.Should().Be(estado);
    }

    [Theory]
    [InlineData(EstadoLead.Nuevo, EstadoLead.EnCaptura, true)]
    [InlineData(EstadoLead.EnCaptura, EstadoLead.EnCaptura, false)]
    [InlineData(EstadoLead.Precalificado, EstadoLead.Precalificado, false)]
    [InlineData(EstadoLead.Asignado, EstadoLead.Asignado, false)]
    [InlineData(EstadoLead.Perdido, EstadoLead.Perdido, false)]
    public void Paso_2_iniciar_solo_pasa_de_NUEVO_a_EN_CAPTURA(EstadoLead antes, EstadoLead despues, bool cambia)
    {
        var lead = Datos.EnEstado(antes);

        lead.IniciarCaptura().Should().Be(cambia);
        lead.Estado.Should().Be(despues);
    }

    [Theory]
    [InlineData(EstadoLead.Nuevo, true)]
    [InlineData(EstadoLead.EnCaptura, true)]
    [InlineData(EstadoLead.Precalificado, true)]
    [InlineData(EstadoLead.Asignado, false)]
    [InlineData(EstadoLead.EnGestion, false)]
    [InlineData(EstadoLead.Desembolsado, false)]
    [InlineData(EstadoLead.Perdido, false)]
    public void Paso_58_la_linea_solo_cambia_antes_de_asignar(EstadoLead estado, bool admite)
    {
        var lead = Datos.EnEstado(estado);

        lead.ElegirLinea("CONSUMO").Should().Be(admite);
        lead.LineaCodigo.Should().Be(admite ? "CONSUMO" : Datos.Linea);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("LLLLLLLLLLLLLLLLLLLLL")]
    public void Elegir_una_linea_no_valida_falla(string linea) =>
        FluentActions.Invoking(() => Datos.Lead().ElegirLinea(linea)).Should().Throw<ArgumentException>();

    [Fact]
    public void Nada_de_Lead_se_escribe_desde_fuera()
    {
        typeof(Lead).GetProperties().Should().AllSatisfy(p => (p.SetMethod?.IsPublic ?? false).Should().BeFalse());
        typeof(Lead).GetConstructors().Should().BeEmpty();
        typeof(Lead).GetFields().Should().AllSatisfy(f => f.IsLiteral.Should().BeTrue());
    }

    [Fact]
    public void La_prioridad_y_el_asesor_no_retroceden_con_un_evento_viejo_o_repetido()
    {
        var lead = Datos.Lead();
        var ahora = DateTimeOffset.UtcNow;
        var regla = Guid.NewGuid();
        var asesor = Guid.NewGuid();

        lead.RegistrarPrioridad(Prioridad.Caliente, regla, ahora).Should().BeTrue();
        lead.RegistrarPrioridad(Prioridad.Frio, regla, ahora).Should().BeFalse();
        lead.RegistrarPrioridad(Prioridad.Frio, regla, ahora.AddSeconds(-1)).Should().BeFalse();
        lead.RegistrarAsesor(asesor, regla, ahora).Should().BeTrue();
        lead.RegistrarAsesor(Guid.NewGuid(), regla, ahora.AddSeconds(-1)).Should().BeFalse();

        (lead.Prioridad, lead.IdReglaPrioridad, lead.IdAsesor)
            .Should()
            .Be((Prioridad.Caliente, (Guid?)regla, (Guid?)asesor));
    }

    [Fact]
    public void Paso_11_vincularCRM_no_retrocede_con_un_envio_viejo_o_repetido()
    {
        var lead = Datos.Lead();
        var ahora = DateTimeOffset.UtcNow;

        lead.VincularCrm("CRM-1", ahora).Should().BeTrue();
        lead.VincularCrm("CRM-2", ahora).Should().BeFalse();
        lead.VincularCrm("CRM-2", ahora.AddSeconds(-1)).Should().BeFalse();
        FluentActions.Invoking(() => lead.VincularCrm(" ", ahora)).Should().Throw<ArgumentException>();

        (lead.IdCrm, lead.CrmSincronizadoEn).Should().Be(("CRM-1", (DateTimeOffset?)ahora));
    }
}
