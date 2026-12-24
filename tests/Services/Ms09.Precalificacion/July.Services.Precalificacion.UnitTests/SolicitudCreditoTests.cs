using July.Services.Precalificaciones.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Precalificaciones.UnitTests;

/// <summary>La tabla de decisión (CU-08 flujo 2, paso 68, A10, A11 y A12).</summary>
public class SolicitudCreditoTests
{
    [Theory]
    // Capacidad 210 y umbral 189.
    [InlineData(188.99, ResultadoPrecalificacion.Apto)]
    [InlineData(189.00, ResultadoPrecalificacion.Apto)]
    [InlineData(189.01, ResultadoPrecalificacion.ARevisar)]
    [InlineData(209.99, ResultadoPrecalificacion.ARevisar)]
    [InlineData(210.00, ResultadoPrecalificacion.ARevisar)]
    [InlineData(210.01, ResultadoPrecalificacion.NoApto)]
    public void La_cuota_frente_a_la_capacidad_en_cada_frontera(double cuota, ResultadoPrecalificacion esperado)
    {
        var solicitud = Datos.Solicitud((decimal)cuota);

        solicitud.Precalificar(Datos.Regla()).Should().Be(esperado);

        (solicitud.CapacidadPago, solicitud.VersionReglas).Should().Be((210m, "v1"));
    }

    [Theory]
    [InlineData(210.00, ResultadoPrecalificacion.Apto)]
    [InlineData(210.01, ResultadoPrecalificacion.NoApto)]
    public void Con_umbral_1_no_hay_revision(double cuota, ResultadoPrecalificacion esperado) =>
        Datos.Solicitud((decimal)cuota).Precalificar(Datos.Regla(umbral: 1)).Should().Be(esperado);

    [Theory]
    [InlineData(1000.10, 150.02)] // 150,015 se aleja del cero.
    [InlineData(0, 0)] // Sin ingresos ninguna cuota cabe.
    public void La_capacidad_se_redondea_a_dos_decimales(double ingresos, double capacidad)
    {
        var solicitud = Datos.Solicitud(ingresos: (decimal)ingresos);

        solicitud.Precalificar(Datos.Regla());

        solicitud.CapacidadPago.Should().Be((decimal)capacidad);
        solicitud.Resultado.Should().Be(ResultadoPrecalificacion.NoApto);
    }

    [Theory]
    [InlineData(17, ResultadoPrecalificacion.NoApto)]
    [InlineData(18, ResultadoPrecalificacion.Apto)]
    [InlineData(75, ResultadoPrecalificacion.Apto)]
    [InlineData(76, ResultadoPrecalificacion.NoApto)]
    public void C1_la_edad_en_cada_extremo(int edad, ResultadoPrecalificacion esperado)
    {
        var solicitud = Datos.Solicitud(edad: edad);

        solicitud.Precalificar(Datos.Regla()).Should().Be(esperado);

        var fuera = esperado == ResultadoPrecalificacion.NoApto;
        solicitud.Factores[0].Contains("fuera del rango", StringComparison.Ordinal).Should().Be(fuera);
        solicitud.ExplicarResultado().Contains("Tu edad está fuera", StringComparison.Ordinal).Should().Be(fuera);
        solicitud.ResultadoCondicionado.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, CondicionSocio.Socio, true)]
    [InlineData(35, CondicionSocio.PorVerificar, true)]
    [InlineData(35, CondicionSocio.NoSocio, false)]
    [InlineData(35, CondicionSocio.Socio, false)]
    public void A10_sin_edad_o_sin_condicion_queda_condicionado(int? edad, CondicionSocio condicion, bool esperado)
    {
        var solicitud = Datos.Solicitud(edad: edad, condicion: condicion);

        solicitud.Precalificar(Datos.Regla()).Should().Be(ResultadoPrecalificacion.Apto);

        solicitud.ResultadoCondicionado.Should().Be(esperado);
        solicitud.Factores.Any(f => f.Contains("condicionado", StringComparison.Ordinal)).Should().Be(esperado);
    }

    [Theory]
    [InlineData(180)]
    [InlineData(200)]
    [InlineData(300)]
    public void C1_y_C2_explica_con_sus_factores_y_nunca_dice_aprobado(int cuota)
    {
        var solicitud = Datos.Solicitud(cuota);
        solicitud.Precalificar(Datos.Regla());

        var explicacion = solicitud.ExplicarResultado();

        solicitud
            .Factores.Should()
            .Equal(
                $"Cuota de {cuota},00 USD frente a una capacidad de pago de 210,00 USD.",
                "Se tomó en cuenta la actividad económica que declaraste.",
                "Ya eres socio de la cooperativa."
            );
        explicacion.Should().ContainAll(solicitud.Factores).And.Contain("preliminar y no vinculante");
        explicacion.ToUpperInvariant().Should().NotContain("APROBADO");
    }

    [Fact]
    public void Explicar_exige_haber_precalificado()
    {
        var explicar = () => Datos.Solicitud().ExplicarResultado();

        explicar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void C3_el_numero_de_caso_y_los_identificadores_se_repiten_con_la_misma_decision()
    {
        var (id, simulacion) = (Guid.NewGuid(), Guid.NewGuid());
        var regla = Datos.Regla();
        string Numero(Guid solicitud, int cuota, string version)
        {
            var s = Datos.Solicitud(cuota, id: solicitud, simulacion: simulacion);
            s.Precalificar(Datos.Regla(version: version));
            return s.DerivarARevision();
        }

        var numero = Numero(id, 200, regla.Version);

        numero.Should().MatchRegex("^REV-[0-9A-F]{10}$").And.Be(Numero(id, 200, "v1"));
        numero.Should().NotBe(Numero(id, 200, "v2")).And.NotBe(Numero(Guid.NewGuid(), 200, "v1"));
        var a = Datos.Solicitud(id: id, simulacion: simulacion);
        var b = Datos.Solicitud(id: id, simulacion: simulacion);
        a.Precalificar(regla);
        b.Precalificar(regla);
        a.Identificador("x").Should().Be(b.Identificador("x")).And.NotBe(a.Identificador("y"));
    }

    [Theory]
    [InlineData(180)]
    [InlineData(300)]
    public void Solo_A_REVISAR_abre_un_caso(int cuota)
    {
        var solicitud = Datos.Solicitud(cuota);
        solicitud.Precalificar(Datos.Regla());

        var derivar = () => solicitud.DerivarARevision();

        derivar.Should().Throw<InvalidOperationException>();
        solicitud.NumeroCasoRevision.Should().BeNull();
    }
}
