using July.Services.Comprension.Features.DetectarIntencion.V1;
using NetArchTest.Rules;
using Tests.Shared.Reglas;

namespace July.Services.Comprension.DependencyTests;

[Trait("Category", "Dependencias")]
public class DependenciasTests
{
    private readonly ReglasServicio _reglas = new(typeof(ICatalogoLineas).Assembly, "July.Services.Comprension");

    [Fact]
    public void Features_no_depende_de_datos_ni_de_clientes() => _reglas.Features().Should().BeEmpty();

    [Fact]
    public void No_depende_de_otros_servicios() => _reglas.OtrosServicios().Should().BeEmpty();

    [Fact]
    public void No_tiene_estado() =>
        Types
            .InAssembly(typeof(ICatalogoLineas).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Oracle", "July.BuildingBlocks.Persistence")
            .GetResult()
            .IsSuccessful.Should()
            .BeTrue();
}
