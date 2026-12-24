using July.Services.Catalogo.Models;
using July.Services.Catalogo.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Catalogo.UnitTests;

public class LineaCreditoTests
{
    [Fact]
    public void Publicar_deja_una_version_vigente_con_plazos_ordenados_y_requisitos_en_su_orden()
    {
        var id = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;

        var linea = LineaCredito.Publicar(id, "MICRO", "v1", 0.156m, Datos.Linea(), Datos.Productos, ahora);

        (linea.IdLineaVersion, linea.Codigo, linea.Version, linea.Tasa, linea.Vigente, linea.PublicadoPor)
            .Should()
            .Be((id, "MICRO", "v1", 0.156m, true, Datos.Productos));
        linea.PublicadoEn.Should().Be(ahora);
        linea.Plazos.Should().Equal(6, 12, 18);
        linea.PalabrasClave.Should().Equal("capital", "negocio");
        linea.Requisitos.Should().Equal("Cédula", "RUC");
        linea.RequisitosAfiliacion.Should().Equal("Apertura de cuenta");
    }

    [Fact]
    public void ConTasa_copia_todo_menos_la_tasa_y_la_autoria_y_Retirar_solo_quita_la_vigencia()
    {
        var anterior = Datos.Version();
        var quien = Guid.NewGuid();

        var nueva = anterior.ConTasa(Guid.NewGuid(), "v2", 0.17m, quien, DateTimeOffset.UtcNow);
        anterior.Retirar();

        nueva
            .Should()
            .BeEquivalentTo(anterior, o =>
                o.Excluding(l => l.IdLineaVersion)
                    .Excluding(l => l.Version)
                    .Excluding(l => l.Tasa)
                    .Excluding(l => l.PublicadoPor)
                    .Excluding(l => l.PublicadoEn)
                    .Excluding(l => l.Vigente)
            );
        (nueva.Version, nueva.Tasa, nueva.PublicadoPor, nueva.Vigente).Should().Be(("v2", 0.17m, quien, true));
        (anterior.Vigente, anterior.Tasa).Should().Be((false, 0.16m));
    }

    [Theory]
    [InlineData("500", null)]
    [InlineData("20000", 6)]
    [InlineData("1000.50", 18)]
    public void ValidarCondiciones_vale_dentro_del_rango_y_con_un_plazo_permitido(string monto, int? plazo) =>
        Datos.Version().ValidarCondiciones(Numero(monto), plazo).Should().BeNull();

    [Theory]
    [InlineData("499.99", null, "El monto para Microcrédito va de 500 a 20000 dólares.")]
    [InlineData("20000.01", 12, "El monto para Microcrédito va de 500 a 20000 dólares.")]
    [InlineData("1000", 7, "Los plazos para Microcrédito son 6, 12 y 18 meses.")]
    public void Paso_40f_ValidarCondiciones_devuelve_el_motivo_con_lo_permitido(
        string monto,
        int? plazo,
        string motivo
    ) => Datos.Version().ValidarCondiciones(Numero(monto), plazo).Should().Be(motivo);

    [Fact]
    public void El_motivo_con_un_solo_plazo_y_montos_con_centavos()
    {
        var datos = Datos.Linea() with { Plazos = [12], MontoMinimo = 500.5m };
        var linea = LineaCredito.Publicar(Guid.NewGuid(), "M", "v1", 0.1m, datos, Datos.Productos, default);

        linea.ValidarCondiciones(1000, 6).Should().Be("El plazo para Microcrédito es de 12 meses.");
        linea.ValidarCondiciones(1, null).Should().Be("El monto para Microcrédito va de 500.50 a 20000 dólares.");
    }

    [Theory]
    [InlineData(CondicionSocio.Socio, 2)]
    [InlineData(CondicionSocio.NoSocio, 3)]
    [InlineData(CondicionSocio.PorVerificar, 3)]
    public void Paso_74_los_requisitos_dependen_de_la_condicion(CondicionSocio condicion, int cuantos)
    {
        var requisitos = Datos.Version().RequisitosPara(condicion);

        requisitos.Should().HaveCount(cuantos).And.StartWith(["Cédula", "RUC"]);
    }

    [Fact]
    public void Coincide_solo_con_la_misma_publicacion()
    {
        var linea = Datos.Version();
        var d = Datos.Linea();

        linea
            .Coincide("MICRO", d with { Plazos = [6, 12, 18], MontoMinimo = 500.00m }, Datos.Productos)
            .Should()
            .BeTrue();
        linea.Coincide("OTRA", d, Datos.Productos).Should().BeFalse();
        linea.Coincide("MICRO", d, Guid.NewGuid()).Should().BeFalse();
        DatosLinea[] distintos =
        [
            d with
            {
                Nombre = "x",
            },
            d with
            {
                MontoMinimo = 1,
            },
            d with
            {
                MontoMaximo = 1,
            },
            d with
            {
                SeguroTasaMensual = 0.1m,
            },
            d with
            {
                CargosFijos = 1,
            },
            d with
            {
                Plazos = [6],
            },
            d with
            {
                PalabrasClave = ["negocio"],
            },
            d with
            {
                Requisitos = ["RUC", "Cédula"],
            },
            d with
            {
                RequisitosAfiliacion = [],
            },
        ];
        distintos.Should().AllSatisfy(x => linea.Coincide("MICRO", x, Datos.Productos).Should().BeFalse());
    }

    [Theory]
    [InlineData("MICRO", "MICRO", "tasaMicro")]
    [InlineData("MICRO_AGRO", "MICROAGRO", "tasaMicroAgro")]
    [InlineData("A_1_", "A1", "tasaA1")]
    public void La_clave_de_la_tasa_no_tiene_guiones_bajos(string codigo, string clave, string parametro)
    {
        LineaTasa.Normalizar(codigo).Should().Be(clave);
        LineaTasa.Parametro(codigo).Should().Be(parametro);
    }

    [Fact]
    public void La_tasa_no_retrocede_con_un_evento_anterior_y_cada_uso_cambia_la_revision()
    {
        var ahora = DateTimeOffset.UtcNow;
        var quien = Guid.NewGuid();
        var tasa = LineaTasa.Registrar("MICRO", 0.16m, Datos.Productos, ahora);

        tasa.Actualizar(0.10m, quien, ahora.AddTicks(-1)).Should().BeFalse();
        (tasa.Tasa, tasa.AprobadoPor, tasa.Revision).Should().Be((0.16m, Datos.Productos, 0));
        tasa.Actualizar(0.17m, quien, ahora.AddMinutes(1)).Should().BeTrue();
        (tasa.Tasa, tasa.AprobadoPor, tasa.OcurridoEn, tasa.Revision)
            .Should()
            .Be((0.17m, quien, ahora.AddMinutes(1), 1));
        tasa.Usar();
        tasa.Revision.Should().Be(2);
    }

    private static decimal Numero(string texto) =>
        decimal.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);
}
