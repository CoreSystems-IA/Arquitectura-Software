using System.Text.RegularExpressions;
using July.Services.Leads.Models;
using Tests.Shared.Contratos;
using Tests.Shared.Reglas;

namespace July.Services.Leads.DependencyTests;

[Trait("Category", "Dependencias")]
public partial class DependenciasTests
{
    private readonly ReglasServicio _reglas = new(typeof(Lead).Assembly, "July.Services.Leads");

    [Fact]
    public void Models_y_ValueObjects_no_dependen_de_infraestructura() => _reglas.Dominio().Should().BeEmpty();

    [Fact]
    public void Features_no_depende_de_datos_ni_de_clientes() => _reglas.Features().Should().BeEmpty();

    [Fact]
    public void Contracts_no_depende_de_datos_ni_de_endpoints() => _reglas.Contracts().Should().BeEmpty();

    [Fact]
    public void No_depende_de_otros_servicios() => _reglas.OtrosServicios().Should().BeEmpty();

    /// <summary>CA1: fuera de MS-05 nadie referencia su proyecto (el tipo Lead) ni escribe su tabla.</summary>
    [Fact]
    public void Ningun_otro_servicio_toca_el_tipo_Lead_ni_la_tabla_LEAD()
    {
        var servicios = Path.Combine(ContratoOpenApi.Raiz(), "src");
        var ajenos = Directory
            .EnumerateFiles(servicios, "*.cs*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".csproj", StringComparison.Ordinal))
            .Select(f => (Ruta: Path.GetRelativePath(servicios, f).Replace('\\', '/'), Archivo: f))
            .Where(f =>
                !f.Ruta.StartsWith("Services/Ms05.Leads/", StringComparison.Ordinal)
                && !f.Ruta.StartsWith("Aspire/July.AppHost/", StringComparison.Ordinal)
                && !f.Ruta.Contains("/obj/", StringComparison.Ordinal)
                && !f.Ruta.Contains("/bin/", StringComparison.Ordinal)
            )
            .ToList();

        ajenos.Should().NotBeEmpty();
        ajenos.Where(f => AccesoALead().IsMatch(File.ReadAllText(f.Archivo))).Select(f => f.Ruta).Should().BeEmpty();
    }

    [Theory]
    [InlineData("UPDATE ms05.lead SET ESTADO = 'PERDIDO'", true)]
    [InlineData("builder.ToTable(\"LEAD\")", true)]
    [InlineData("using July.Services.Leads.Models;", true)]
    [InlineData("<ProjectReference Include=\"..\\July.Services.Leads.csproj\" />", true)]
    [InlineData("using July.Services.Shared.Leads;", false)]
    [InlineData("new LeadPrecalificado(IdLead)", false)]
    public void La_busqueda_de_accesos_distingue_los_eventos_del_tipo(string texto, bool acceso) =>
        AccesoALead().IsMatch(texto).Should().Be(acceso);

    [GeneratedRegex("""(?i:\b(FROM|INTO|UPDATE|JOIN)\s+(MS05\.)?LEAD\b)|ToTable\("LEAD"|July\.Services\.Leads\b""")]
    private static partial Regex AccesoALead();
}
