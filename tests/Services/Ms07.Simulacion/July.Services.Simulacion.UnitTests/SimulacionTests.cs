using July.Services.Simulaciones.Models;
using July.Services.Simulaciones.TestShared;

namespace July.Services.Simulaciones.UnitTests;

/// <summary>Los valores esperados se calcularon aparte (decimal de 50 cifras).</summary>
public class SimulacionTests
{
    [Theory]
    [InlineData(5000, 24, 244.82, 875.56, 60, 5945.56, 244.70)]
    [InlineData(5000, 12, 453.65, 443.86, 30, 5483.86, 453.71)]
    [InlineData(5000, 36, 175.79, 1328.22, 90, 6428.22, 175.57)]
    public void Pasos_38_y_44_calcula_cuota_intereses_seguros_y_total(
        double monto,
        int plazo,
        double cuota,
        double intereses,
        double seguros,
        double total,
        double ultima
    )
    {
        var s = Datos.Simulacion((decimal)monto, plazo);

        (s.CuotaMensual, s.Intereses, s.Seguros, s.Cargos, s.TotalPagar)
            .Should()
            .Be(((decimal)cuota, (decimal)intereses, (decimal)seguros, 10m, (decimal)total));
        s.GenerarTablaAmortizacion()[^1].Valor.Should().Be((decimal)ultima);
        (s.Tasa, s.LineaCodigo, s.LineaVersion).Should().Be((0.16m, "MICRO", "v1"));
    }

    [Fact]
    public void Paso_40_la_primera_fila_separa_interes_y_capital()
    {
        var fila = Datos.Simulacion().GenerarTablaAmortizacion()[0];

        fila.Should().Be(new ValueObjects.Cuota(1, 244.82m, 178.15m, 66.67m, 4821.85m));
    }

    [Fact]
    public void Sin_interes_la_cuota_es_monto_entre_plazo()
    {
        var s = Datos.Simulacion(1200, 12, linea: Datos.Linea(0m, seguro: 0, cargos: 0));

        (s.CuotaMensual, s.Intereses, s.TotalPagar).Should().Be((100m, 0m, 1200m));
    }

    [Theory]
    [InlineData(500, 6, 0.16)]
    [InlineData(1234.57, 12, 0.156)]
    [InlineData(20000, 36, 0.9999)]
    [InlineData(999999999.99, 360, 0.0001)]
    [InlineData(1, 360, 0)]
    [InlineData(100, 32767, 0.99)]
    public void C1_la_tabla_suma_el_monto_exacto_y_deja_saldo_cero(double monto, int plazo, double tasa)
    {
        var s = Datos.Simulacion((decimal)monto, plazo, linea: Datos.Linea((decimal)tasa));

        var tabla = s.GenerarTablaAmortizacion();

        tabla.Should().HaveCount(plazo);
        tabla.Sum(c => c.Capital).Should().Be((decimal)monto);
        tabla[^1].Saldo.Should().Be(0m);
        tabla.Should().OnlyContain(c => c.Saldo >= 0 && c.Capital >= 0 && c.Valor == c.Capital + c.Interes);
        tabla.Sum(c => c.Interes).Should().Be(s.Intereses);
        s.TotalPagar.Should().Be(s.Monto + s.Intereses + s.Seguros + s.Cargos);
    }

    [Theory]
    [InlineData(180, 5000, 36)]
    [InlineData(175.79, 5000, 36)]
    [InlineData(150, 4250, 36)]
    [InlineData(175.78, 4950, 36)]
    public void Paso_72l_sugiere_primero_mas_plazo_y_luego_menos_monto(double capacidad, double monto, int plazo)
    {
        var origen = Datos.Simulacion();
        var id = Guid.NewGuid();

        var otra = origen.SugerirAlternativa((decimal)capacidad, Datos.Linea(), id, DateTimeOffset.UtcNow)!;

        (otra.IdSimulacion, otra.IdSolicitud, otra.Origen)
            .Should()
            .Be((id, origen.IdSolicitud, OrigenSimulacion.Sugerida));
        (otra.Monto, otra.Plazo).Should().Be(((decimal)monto, plazo));
        otra.CuotaMensual.Should().BeLessThanOrEqualTo((decimal)capacidad);
    }

    [Fact]
    public void La_alternativa_no_pasa_del_monto_original_ni_de_la_linea()
    {
        var linea = Datos.Linea();
        var porEncima = Datos.Simulacion(5020, 36);
        var fueraDeLinea = Datos.Simulacion(30000, 12);

        porEncima.SugerirAlternativa(10000, linea, Guid.NewGuid(), DateTimeOffset.UtcNow)!.Monto.Should().Be(5000);
        fueraDeLinea.SugerirAlternativa(10000, linea, Guid.NewGuid(), DateTimeOffset.UtcNow)!.Monto.Should().Be(20000);
    }

    [Theory]
    [InlineData(5000, 1)]
    [InlineData(400, 1000)]
    public void Si_ninguna_cabe_no_hay_alternativa(double monto, double capacidad)
    {
        var origen = Datos.Simulacion((decimal)monto);

        origen
            .SugerirAlternativa((decimal)capacidad, Datos.Linea(), Guid.NewGuid(), DateTimeOffset.UtcNow)
            .Should()
            .BeNull();
    }
}
