using System.Diagnostics;
using System.Text.Json;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.BuildingBlocks.UnitTests.Shared;

public class ValorClsJsonTests
{
    [Fact]
    public void Las_enumeraciones_viajan_con_su_valor_de_CLS_01()
    {
        JsonSerializer.Serialize(CondicionSocio.NoSocio).Should().Be("\"NO_SOCIO\"");
        JsonSerializer.Deserialize<OrigenDato?>("\"VERIFICADO_AGENCIA\"").Should().Be(OrigenDato.VerificadoAgencia);
        JsonSerializer.Deserialize<OrigenDato?>("null").Should().BeNull();
    }

    [Theory]
    [InlineData("\"NoSocio\"")]
    [InlineData("\"socio\"")]
    [InlineData("1")]
    public void Un_valor_desconocido_es_JsonException(string json)
    {
        var leer = () => JsonSerializer.Deserialize<CondicionSocio>(json);

        leer.Should().Throw<JsonException>();
    }

    [Fact]
    public void Todas_las_enumeraciones_llevan_el_convertidor()
    {
        var sinConvertidor = typeof(ValorCls)
            .Assembly.GetTypes()
            .Where(t => t.IsEnum)
            .Where(t => !t.IsDefined(typeof(System.Text.Json.Serialization.JsonConverterAttribute), inherit: false));

        sinConvertidor.Should().BeEmpty();
    }

    [Fact]
    public void Un_evento_toma_el_traceparent_de_la_actividad_en_curso()
    {
        using var actividad = new Activity("prueba").SetIdFormat(ActivityIdFormat.W3C).Start();

        new EnviarAviso { Contenido = "aviso" }
            .Traceparent.Should()
            .Be(actividad.Id);
    }
}
