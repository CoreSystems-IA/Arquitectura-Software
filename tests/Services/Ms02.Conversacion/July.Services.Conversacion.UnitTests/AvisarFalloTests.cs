using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>El mensaje que agota los intentos y va a fallidos.</summary>
public sealed partial class AtenderMensajeTests
{
    [Fact]
    public async Task Sin_atender_responde_sin_cambiar_el_paso_y_repite_las_opciones()
    {
        await RegistradoAsync();
        var (paso, mensajes, opciones) = (Conversacion.UltimoPaso, Conversacion.Historial.Count, Ultimo.Opciones);

        (await AvisarFalloAsync(Datos.Recibido("hola"))).Should().BeTrue();

        Ultimo.Contenido.Should().StartWith("No pude completar tu pedido.");
        Ultimo.Opciones.Should().Equal(opciones);
        Conversacion.UltimoPaso.Should().Be(paso);
        Conversacion.Historial.Should().HaveCount(mensajes + 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sin_atender_no_escribe_si_esta_DERIVADA_o_el_mensaje_ya_se_atendio(bool derivada)
    {
        await RegistradoAsync();
        var mensaje = Datos.Recibido("hola");
        if (derivada)
        {
            Conversacion.Traspasar(Guid.NewGuid());
        }
        else
        {
            await _e.AtenderAsync(mensaje);
        }

        var enviados = _e.Publicador.Enviados.Count();

        (await AvisarFalloAsync(mensaje)).Should().BeFalse();

        _e.Publicador.Enviados.Should().HaveCount(enviados);
    }

    [Theory]
    [InlineData(TipoCanal.Web)]
    [InlineData(TipoCanal.Whatsapp)]
    public async Task Sin_atender_y_sin_conversacion_responde_sin_crearla(TipoCanal canal)
    {
        (await AvisarFalloAsync(Datos.Recibido("hola", canal))).Should().BeTrue();

        Ultimo.Contenido.Should().StartWith("No pude completar tu pedido.");
        _e.Conversaciones.Conversaciones.Should().BeEmpty();
    }

    [Theory]
    [InlineData(TipoCanal.Web)]
    [InlineData(TipoCanal.Whatsapp)]
    public async Task Sin_atender_con_MS04_caido_responde_igual(TipoCanal canal)
    {
        await _e.AtenderAsync(Datos.Recibido("hola", canal));
        _e.Prospectos.Falla = new HttpRequestException("caído");
        var mensajes = Conversacion.Historial.Count;

        (await AvisarFalloAsync(Datos.Recibido("Acepto", canal))).Should().BeTrue();

        // En la web la sesión basta para hallar la conversación; en WhatsApp no.
        Conversacion.Historial.Should().HaveCount(canal == TipoCanal.Web ? mensajes + 1 : mensajes);
        Ultimo.Contenido.Should().StartWith("No pude completar tu pedido.");
    }

    private async Task<bool> AvisarFalloAsync(MensajeRecibido mensaje) =>
        (
            await new AvisarFalloManejador(
                _e.Conversaciones,
                _e.Prospectos,
                new Salida(_e.Publicador, _e.Prospectos, Datos.Cifrador, _e.Reloj),
                _e.Publicador,
                Datos.Cifrador
            ).HandleAsync(new(mensaje), Cancelacion)
        ).Valor;
}
