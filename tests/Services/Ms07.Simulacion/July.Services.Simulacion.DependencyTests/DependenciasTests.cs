using July.Services.Simulaciones.Models;
using Tests.Shared.Reglas;

namespace July.Services.Simulaciones.DependencyTests;

[Trait("Category", "Dependencias")]
public class DependenciasTests
{
    private readonly ReglasServicio _reglas = new(typeof(Models.Simulacion).Assembly, "July.Services.Simulaciones");

    [Fact]
    public void Models_y_ValueObjects_no_dependen_de_infraestructura() => _reglas.Dominio().Should().BeEmpty();

    [Fact]
    public void Features_no_depende_de_datos_ni_de_clientes() => _reglas.Features().Should().BeEmpty();

    [Fact]
    public void Contracts_no_depende_de_datos_ni_de_endpoints() => _reglas.Contracts().Should().BeEmpty();

    [Fact]
    public void No_depende_de_otros_servicios() => _reglas.OtrosServicios().Should().BeEmpty();
}
