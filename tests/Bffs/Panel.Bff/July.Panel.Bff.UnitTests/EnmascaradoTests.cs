using System.Text.Json.Nodes;
using July.Panel.Bff.Models;

namespace July.Panel.Bff.UnitTests;

public sealed class EnmascaradoTests
{
    [Theory]
    [InlineData("0991112233", "******2233")]
    [InlineData("123", "******")]
    public void Numero_deja_los_cuatro_ultimos(string valor, string esperado) =>
        Enmascarado.Numero(valor).Should().Be(esperado);

    [Theory]
    [InlineData("ana@prueba.ec", "a***@prueba.ec")]
    [InlineData("sin-arroba", "***")]
    [InlineData("@prueba.ec", "***")]
    public void Correo_deja_la_inicial_y_el_dominio(string valor, string esperado) =>
        Enmascarado.Correo(valor).Should().Be(esperado);

    [Theory]
    [InlineData("Ana Prueba", "Ana P.")]
    [InlineData("Ana María  Prueba Ficticia", "Ana M. P. F.")]
    [InlineData("Ana", "A.")]
    [InlineData("", "")]
    public void Nombres_no_deja_ningun_apellido(string valor, string esperado) =>
        Enmascarado.Nombres(valor).Should().Be(esperado);

    [Theory]
    [InlineData("mi cédula es 0100000009.", "mi cédula es ******0009.")]
    [InlineData("llámame al 099 111 2233 hoy", "llámame al ******2233 hoy")]
    [InlineData("+593991112233", "******2233")]
    [InlineData("escribe a ana@prueba.ec", "escribe a a***@prueba.ec")]
    [InlineData("quiero 15000 a 24 meses, el 2027-01-05", "quiero 15000 a 24 meses, el 2027-01-05")]
    [InlineData("lead 0193a1b2-1111-7000-8000-123456789012", "lead 0193a1b2-1111-7000-8000-123456789012")]
    public void Texto_tapa_numeros_largos_y_correos(string valor, string esperado) =>
        Enmascarado.Texto(valor).Should().Be(esperado);

    [Fact]
    public void Aplicar_recorre_objetos_y_listas_por_nombre_de_campo()
    {
        var nodo = JsonNode.Parse(
            """
            [{"nombres":"Ana Prueba","cedula":"0100000009","telefono":"0991112233","correo":"ana@prueba.ec",
              "idAsesor":"11111111-1111-1111-1111-111111111111","monto":5000,"edad":null,
              "historial":[{"contenido":"soy 0100000009","opciones":["0991112233","Sí"]}],
              "motivoCierre":"no contesta al 0991112233"}]
            """
        );

        var salida = Enmascarado.Aplicar(nodo)!.ToJsonString();

        salida.Should().NotContain("0100000009").And.NotContain("0991112233").And.NotContain("Prueba\"");
        salida.Should().NotContain("motivoCierre").And.Contain("11111111-1111-1111-1111-111111111111");
        salida.Should().Contain("******0009").And.Contain("a***@prueba.ec").And.Contain("5000");
    }

    [Fact]
    public void El_motivo_de_cierre_que_se_deja_ver_tambien_sale_sin_numeros()
    {
        var nodo = JsonNode.Parse("""{"motivoCierre":"no contesta al 0991112233"}""");

        ((string?)Enmascarado.Aplicar(nodo, veMotivoCierre: true)!["motivoCierre"])
            .Should()
            .Be("no contesta al ******2233");
    }

    [Fact]
    public void Aplicar_admite_una_respuesta_vacia() => Enmascarado.Aplicar(null).Should().BeNull();
}
