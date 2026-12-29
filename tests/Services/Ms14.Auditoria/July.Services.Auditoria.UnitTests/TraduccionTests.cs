using System.Runtime.CompilerServices;
using System.Text;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Auditoria.Features.RegistrarEvento.V1;
using July.Services.Auditoria.Models;
using July.Services.Auditoria.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Auditoria.UnitTests;

public class TraduccionTests
{
    private static readonly string[] Comandos = ["ms01.enviar-mensaje", "ms13.enviar-aviso"];

    [Fact]
    public void C1_todos_los_eventos_de_July_tienen_traduccion_y_muestra()
    {
        var claves = Eventos()
            .Select(t => ((IntegrationEvent)RuntimeHelpers.GetUninitializedObject(t)).ClaveEnrutamiento)
            .ToList();

        claves.Should().NotBeEmpty();
        Traduccion.Claves.Should().Contain(claves);
        Datos.Muestras().Select(m => m.GetType()).Should().BeEquivalentTo(Eventos());
    }

    [Fact]
    public void C1_cada_evento_da_sus_filas_y_los_comandos_ninguna()
    {
        foreach (var muestra in Datos.Muestras())
        {
            var traducido = Datos.Traducido(muestra);

            traducido.Id.Should().Be(muestra.Id);
            traducido.OcurridoEn.Should().Be(muestra.OcurridoEn);
            if (Comandos.Contains(muestra.ClaveEnrutamiento))
            {
                traducido.Anotaciones.Should().BeEmpty();
                continue;
            }

            traducido.Anotaciones.Should().NotBeEmpty(muestra.ClaveEnrutamiento);
            foreach (var fila in traducido.Anotaciones)
            {
                var anotar = () => EventoBitacora.Anotar(fila, muestra.OcurridoEn);
                anotar.Should().NotThrow(muestra.ClaveEnrutamiento);
                fila.IdEntidad.Should().NotBeEmpty();
                (fila.Entidad.Length, fila.Atributo.Length, fila.Metodo.Length).Should().NotBe((0, 0, 0));
                fila.Metodo.Should().Contain(".");
                if (fila.Entidad is "Parametro" or "LineaCredito" && fila.Metodo != "LineaCredito.buscar")
                {
                    fila.Capacidad.Should().BeNull();
                }
                else
                {
                    fila.Capacidad.Should().MatchRegex(@"^[1-3]\.[1-3]\.[1-2]\.[1-3]$");
                }
            }
        }
    }

    [Fact]
    public void Ninguna_fila_lleva_contenido_telefono_ni_huella_de_sesion()
    {
        var valores = Datos.Muestras().SelectMany(m => Datos.Traducido(m).Anotaciones).Select(a => a.Valor);

        valores.Should().NotContain(v => v!.Contains("cédula") || v.Contains(Datos.Telefono));
        valores.Should().NotContain([Datos.Huella, "210", "wamid.1", "2020-01-01"]);
    }

    [Fact]
    public void C3_los_vinculos_cuelgan_del_lead()
    {
        var lead = Guid.NewGuid();

        var vinculos = Datos.Muestras(lead).SelectMany(m => Datos.Traducido(m).Vinculos).Distinct().ToList();

        vinculos.Where(v => v.EntidadPadre == "Lead").Should().OnlyContain(v => v.IdPadre == lead);
        vinculos
            .Where(v => v.EntidadPadre == "Lead")
            .Select(v => v.Entidad)
            .Distinct()
            .Should()
            .BeEquivalentTo("Conversacion", "Prospecto", "SolicitudCredito", "Cita");
        vinculos.Should().Contain(v => v.Entidad == "Simulacion" && v.EntidadPadre == "SolicitudCredito");
    }

    [Fact]
    public void El_mensaje_web_va_al_caso_del_chat_del_sitio()
    {
        var fila = Datos.Traducido(Datos.Recibido(Guid.NewGuid(), TipoCanal.Web)).Anotaciones.Single();

        (fila.Paso, fila.Capacidad, fila.IdMensajeOrigen).Should().Be(("1·3a", "1.1.1.2", fila.IdEntidad));
    }

    [Theory]
    [InlineData("ms99.desconocido", "{}")]
    [InlineData("ms04.identidad-validada", "{ esto no es JSON")]
    [InlineData("ms04.identidad-validada", "null")]
    [InlineData("ms04.identidad-validada", "{\"idProspecto\":\"11111111-2222-3333-4444-555555555555\"}")]
    [InlineData(
        "ms04.identidad-validada",
        "{\"id\":\"11111111-2222-3333-4444-555555555555\",\"ocurridoEn\":\"2027-01-04T12:00:00Z\"}"
    )]
    public void Lo_desconocido_o_ilegible_lanza(string clave, string cuerpo)
    {
        var traducir = () => Traduccion.Traducir(clave, Encoding.UTF8.GetBytes(cuerpo));

        traducir.Should().Throw<Exception>();
    }

    private static List<Type> Eventos() =>
        [
            .. typeof(Intencion)
                .Assembly.GetTypes()
                .Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(IntegrationEvent))),
        ];
}
