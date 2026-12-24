using System.Globalization;
using July.Services.Solicitudes.ValueObjects;

namespace July.Services.Solicitudes.UnitTests;

public class LecturaValoresTests
{
    [Theory]
    [InlineData("5000", "5000")]
    [InlineData("  5000 ", "5000")]
    [InlineData("$5.000", "5000")]
    [InlineData("$ 5,000", "5000")]
    [InlineData("USD 5000", "5000")]
    [InlineData("5,000.50", "5000.50")]
    [InlineData("1.400,50", "1400.50")]
    [InlineData("1400,5", "1400.5")]
    [InlineData("1400.50", "1400.50")]
    [InlineData("1.234.567", "1234567")]
    [InlineData("5000 dólares", "5000")]
    [InlineData("5000 Dolares.", "5000")]
    [InlineData("5 mil", "5000")]
    [InlineData("5,5 mil dólares", "5500")]
    [InlineData("999999999999.99", "999999999999.99")]
    [InlineData("999999999 mil", "999999999000")]
    public void Lee_el_dinero(string texto, string esperado) =>
        LecturaValores.Dinero(texto).Should().Be(decimal.Parse(esperado, CultureInfo.InvariantCulture));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mucho")]
    [InlineData("mil")]
    [InlineData("0")]
    [InlineData("0,00")]
    [InlineData("-5000")]
    [InlineData("$-5")]
    [InlineData("5000 o 6000")]
    [InlineData("entre 5 y 6 mil")]
    [InlineData("5 millones")]
    [InlineData("5000,1234")]
    [InlineData("1.400.50")]
    [InlineData("1,400,50")]
    [InlineData("0.500")]
    [InlineData("5 000")]
    [InlineData("1000000000000")]
    [InlineData("1000000000 mil")]
    [InlineData("99999999999999999999999999999999")]
    [InlineData("5000 0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("٥٠٠٠")]
    public void No_adivina_el_dinero(string? texto) => LecturaValores.Dinero(texto).Should().BeNull();

    [Theory]
    [InlineData("24", 24)]
    [InlineData("24 meses", 24)]
    [InlineData("1 mes", 1)]
    [InlineData("24 Meses.", 24)]
    [InlineData("2 años", 24)]
    [InlineData("1 año", 12)]
    [InlineData("2 AÑOS", 24)]
    [InlineData("3 anos", 36)]
    [InlineData("32767", 32767)]
    public void Lee_el_plazo(string texto, int meses) => LecturaValores.Plazo(texto).Should().Be(meses);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-12")]
    [InlineData("1,5 años")]
    [InlineData("12.5")]
    [InlineData("doce")]
    [InlineData("12 o 24")]
    [InlineData("32768")]
    [InlineData("3000 años")]
    public void No_adivina_el_plazo(string? texto) => LecturaValores.Plazo(texto).Should().BeNull();
}
