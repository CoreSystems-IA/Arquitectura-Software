using July.Panel.Bff.Shared;
using NetArchTest.Rules;
using Tests.Shared.Reglas;

namespace July.Panel.Bff.DependencyTests;

[Trait("Category", "Dependencias")]
public class DependenciasTests
{
    private static readonly System.Reflection.Assembly Bff = typeof(PanelExtensions).Assembly;

    [Fact]
    public void No_depende_de_ningun_servicio() =>
        new ReglasServicio(Bff, "July.Panel.Bff").OtrosServicios().Should().BeEmpty();

    [Fact]
    public void De_los_servicios_solo_conoce_lo_compartido() =>
        Bff.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("July.Services.", StringComparison.Ordinal))
            .Should()
            .Equal("July.Services.Shared");

    [Fact]
    public void No_tiene_base_de_datos_ni_Redis() =>
        Types
            .InAssembly(Bff)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Oracle", "StackExchange")
            .GetResult()
            .IsSuccessful.Should()
            .BeTrue();

    [Fact]
    public void Models_no_depende_de_HTTP_ni_de_Features() =>
        Types
            .InAssembly(Bff)
            .That()
            .ResideInNamespace("July.Panel.Bff.Models")
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.AspNetCore", "July.Panel.Bff.Features", "July.Panel.Bff.Clients")
            .GetResult()
            .IsSuccessful.Should()
            .BeTrue();
}
