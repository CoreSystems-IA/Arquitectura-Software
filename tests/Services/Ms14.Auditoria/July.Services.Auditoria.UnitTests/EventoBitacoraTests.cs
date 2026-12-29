using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using July.Services.Auditoria.Models;

namespace July.Services.Auditoria.UnitTests;

public class EventoBitacoraTests
{
    private static readonly Guid Entidad = new("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void La_fecha_queda_en_UTC_y_con_microsegundos()
    {
        var fecha = new DateTimeOffset(2027, 1, 4, 7, 0, 0, TimeSpan.FromHours(-5)).AddTicks(1234567);

        var evento = EventoBitacora.Anotar(Fila(), fecha);

        evento.OcurridoEn.Offset.Should().Be(TimeSpan.Zero);
        evento.OcurridoEn.Should().Be(new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero).AddTicks(1234560));
    }

    [Theory]
    [InlineData(TipoAgente.Colaborador, false)]
    [InlineData(TipoAgente.July, true)]
    public void Solo_el_colaborador_lleva_identificador(TipoAgente agente, bool conId)
    {
        var anotar = () => EventoBitacora.Anotar(Fila(agente, conId ? Guid.NewGuid() : null), DateTimeOffset.UtcNow);

        anotar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void C2_la_huella_usa_el_orden_de_campos_de_fn_evento_hash()
    {
        var evento = Encadenado(6, [0xab, 0xcd]);

        var esperado =
            $"abcd|7|2027-01-04T12:00:00.000000|Lead|{Entidad}|estado||NUEVO|Lead.registrar|1·32|1.2.2.3|JULY||";
        evento.Hash.Should().Equal(SHA256.HashData(Encoding.UTF8.GetBytes(esperado)));
    }

    [Fact]
    public void C2_revisar_detecta_la_huella_alterada_y_la_cadena_rota()
    {
        var primero = Encadenado();
        var segundo = Encadenado(primero.Secuencia, primero.Hash);

        primero.Revisar(0, null).Should().BeNull();
        segundo.Revisar(primero.Secuencia, primero.Hash).Should().BeNull();
        segundo.Revisar(primero.Secuencia, [1]).Should().Be(EventoBitacora.CadenaRota);
        segundo.Revisar(0, primero.Hash).Should().Be(EventoBitacora.CadenaRota);

        typeof(EventoBitacora)
            .GetProperty(nameof(EventoBitacora.ValorNuevo), BindingFlags.Public | BindingFlags.Instance)!
            .SetValue(segundo, "OTRO");
        segundo.Revisar(primero.Secuencia, primero.Hash).Should().Be(EventoBitacora.HuellaAlterada);
    }

    private static Anotacion Fila(TipoAgente agente = TipoAgente.July, Guid? colaborador = null) =>
        new("Lead", Entidad, "estado", "NUEVO", "Lead.registrar", "1·32", "1.2.2.3", agente, colaborador);

    private static EventoBitacora Encadenado(long secuenciaAnterior = 0, byte[]? hashAnterior = null)
    {
        var evento = EventoBitacora.Anotar(Fila(), new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero));
        evento.Encadenar(secuenciaAnterior, hashAnterior, null);
        return evento;
    }
}
