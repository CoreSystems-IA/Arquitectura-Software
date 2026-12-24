using July.Services.Comprension.Features.DetectarIntencion.V1;
using July.Services.Comprension.TestShared;

namespace July.Services.Comprension.UnitTests;

public class TextoProspectoTests
{
    [Theory]
    [InlineData("mi cédula es 1712345678.", "mi cédula es [CEDULA].")]
    [InlineData("cédula 171234567-8", "cédula [CEDULA]")]
    [InlineData("RUC 1712345678001", "RUC [CEDULA]")]
    [InlineData("cédula 110 345 678 9, gracias", "cédula [CEDULA], gracias")]
    [InlineData("es 1103-456-789.", "es [CEDULA].")]
    [InlineData("RUC 1103 456 789 001", "RUC [CEDULA]")]
    [InlineData("cédula 1712345678 24 meses", "cédula [CEDULA] 24 meses")]
    [InlineData("cédula 110-345-678-9 y 15.000 a 24 meses", "cédula [CEDULA] y 15.000 a 24 meses")]
    [InlineData("llámame al 0991234567", "llámame al [TELEFONO]")]
    [InlineData("llámame al 099 123 4567", "llámame al [TELEFONO]")]
    [InlineData("llámame al 099-123-4567, gracias", "llámame al [TELEFONO], gracias")]
    [InlineData("al +593 99 123 4567", "al [TELEFONO]")]
    [InlineData("al +593991234567", "al [TELEFONO]")]
    [InlineData("fijo (07) 234-5678", "fijo [TELEFONO]")]
    [InlineData("escribe a ana.prueba+1@correo.example.ec.", "escribe a [CORREO].")]
    [InlineData("teléfono,0991234567", "teléfono,[TELEFONO]")]
    public void Anonimizar_sustituye_los_datos_personales(string texto, string esperado) =>
        TextoProspecto.Anonimizar(texto).Should().Be(esperado);

    [Theory]
    [InlineData("necesito 15000 a 24 meses")]
    [InlineData("necesito 15.000 a 24 meses")]
    [InlineData("necesito $10,000.00 a 2 años")]
    [InlineData("entre 1000 y 2000 dólares")]
    [InlineData("son 100000000 sucres")]
    [InlineData("necesito 15000 a 24 meses, gano 1 200 al mes")]
    [InlineData("opciones 1000 2000 3000.50")]
    public void Anonimizar_no_toca_los_montos(string texto) => TextoProspecto.Anonimizar(texto).Should().Be(texto);

    [Theory]
    [InlineData("necesito 15000", 15000)]
    [InlineData("necesito 15.000", 15000)]
    [InlineData("necesito $10,000.00", 10000)]
    [InlineData("necesito 1.500,50", 1500.50)]
    [InlineData("necesito 10,5", 10.5)]
    [InlineData("necesito 15 mil", 15000)]
    [InlineData("necesito 2,5 mil.", 2500)]
    public void ContieneMonto_lee_las_formas_escritas(string texto, double monto) =>
        TextoProspecto.ContieneMonto(texto, (decimal)monto).Should().BeTrue();

    [Theory]
    [InlineData("necesito plata", 5000)]
    [InlineData("necesito 500", 5000)]
    [InlineData("a 24 meses", 24)]
    [InlineData("en 2 años", 2)]
    [InlineData("necesito 15 mil", 15)]
    [InlineData("necesito 1234567890123456789012345678901234567890", 1)]
    public void ContieneMonto_rechaza_lo_que_no_es_un_monto_del_texto(string texto, int monto) =>
        TextoProspecto.ContieneMonto(texto, monto).Should().BeFalse();

    [Theory]
    [InlineData("a 24 meses", 24, true)]
    [InlineData("a 1 mes", 1, true)]
    [InlineData("24", 24, true)]
    [InlineData("a 2 años", 24, true)]
    [InlineData("a 1 año", 12, true)]
    [InlineData("a 2 años", 2, false)]
    [InlineData("necesito 24 mil", 24, false)]
    [InlineData("a 12 meses", 24, false)]
    public void ContienePlazo_cuenta_en_meses(string texto, int meses, bool esta) =>
        TextoProspecto.ContienePlazo(texto, meses).Should().Be(esta);

    [Theory]
    [InlineData("un MICRO por favor", true)]
    [InlineData("quiero un microcredito", true)]
    [InlineData("para mi  Negocio.", true)]
    [InlineData("capital   de trabajo", true)]
    [InlineData("para mis negocios", false)]
    [InlineData("un microondas", false)]
    public void Menciona_exige_la_palabra_completa_sin_mayusculas_ni_tildes(string texto, bool mencionada) =>
        TextoProspecto.Menciona(texto, Datos.Micro).Should().Be(mencionada);

    [Fact]
    public void Menciona_ignora_palabras_clave_ausentes_o_vacias()
    {
        TextoProspecto.Menciona("hola", new LineaCatalogo("X", "Equis", null)).Should().BeFalse();
        TextoProspecto.Menciona("hola", new LineaCatalogo("X", "Equis", [" ", null!])).Should().BeFalse();
    }
}
