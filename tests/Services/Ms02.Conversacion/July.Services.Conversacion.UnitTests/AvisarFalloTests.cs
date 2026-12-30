using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Features.CompletarRetiro.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sin_atender_un_retiro_lo_anota_y_lo_dice_tambien_en_DERIVADA(bool derivada)
    {
        await RegistradoAsync();
        if (derivada)
        {
            Conversacion.Traspasar(Guid.NewGuid());
        }

        (await AvisarFalloAsync(Datos.Recibido("retiro mi consentimiento"))).Should().BeTrue();

        Ultimo.Contenido.Should().StartWith("Recibí el retiro de tu consentimiento.");
        Conversacion.UltimoPaso.Should().Be(Pasos.Retirado);
    }

    [Fact]
    public async Task Sin_atender_repetir_el_retiro_pendiente_responde_lo_mismo_sin_otra_fila()
    {
        await RegistradoAsync();
        await AvisarFalloAsync(Datos.Recibido("retiro mi consentimiento"));

        (await AvisarFalloAsync(Datos.Recibido("retiro mi consentimiento"))).Should().BeTrue();

        Ultimo.Contenido.Should().StartWith("Recibí el retiro");
        _e.Conversaciones.Retiros.Should().ContainSingle();
    }

    [Fact]
    public async Task Sin_atender_en_WhatsApp_sin_MS04_anota_el_retiro_evidente_una_sola_vez()
    {
        await RegistradoAsync();
        _e.Prospectos.Falla = new HttpRequestException("caído");

        (await AvisarFalloAsync(Datos.Recibido("revoco mi autorización"))).Should().BeTrue();
        (await AvisarFalloAsync(Datos.Recibido("retiro mi consentimiento"))).Should().BeTrue();

        Ultimo.Contenido.Should().StartWith("Recibí el retiro");
        Ultimo.Opciones.Should().BeEmpty();
        var retiro = _e.Conversaciones.Retiros.Should().ContainSingle().Subject;
        retiro.Clave.Should().MatchRegex("^[0-9a-f]{64}$").And.NotContain(Datos.Telefono);
        retiro.TelefonoCifrado.Should().NotBeNull().And.NotContain(Datos.Telefono);
        // Sin saber cuál es la conversación, no se toca.
        Conversacion.UltimoPaso.Should().Be(Pasos.Registrado);
    }

    [Fact]
    public async Task Sin_atender_pregunta_a_MS03_por_una_frase_que_no_es_evidente()
    {
        await RegistradoAsync();
        _e.Comprension.Respuesta = new(Intencion.RetirarConsentimiento, null);

        await AvisarFalloAsync(Datos.Recibido("ya no usen mis datos", TipoCanal.Whatsapp));

        Ultimo.Contenido.Should().StartWith("Recibí el retiro");
        _e.Conversaciones.Retiros.Should().ContainSingle();
    }

    [Fact]
    public async Task Sin_atender_en_un_paso_sensible_el_texto_no_va_a_MS03()
    {
        await RegistradoAsync();
        Conversacion.GuardarAvance(Pasos.Identidad);
        _e.Comprension.Respuesta = new(Intencion.RetirarConsentimiento, null);
        var aMs03 = _e.Comprension.Textos.Count;

        await AvisarFalloAsync(Datos.Recibido("ya no usen mis datos"));

        _e.Comprension.Textos.Should().HaveCount(aMs03);
        _e.Conversaciones.Retiros.Should().BeEmpty();
        Ultimo.Contenido.Should().StartWith("No pude completar tu pedido.");
    }

    [Theory]
    [InlineData(Pasos.Aviso, TipoCanal.Web)]
    [InlineData(Pasos.MenuBasico, TipoCanal.Web)]
    [InlineData(Pasos.Retirado, TipoCanal.Whatsapp)]
    public async Task Sin_atender_no_anota_donde_no_hay_consentimiento(string paso, TipoCanal canal)
    {
        await _e.AtenderAsync(Datos.Recibido("hola", canal));
        Conversacion.GuardarAvance(paso);

        await AvisarFalloAsync(Datos.Recibido("retiro mi consentimiento", canal));

        _e.Conversaciones.Retiros.Should().BeEmpty();
        Ultimo.Contenido.Should().StartWith("No pude completar tu pedido.");
    }

    [Theory]
    [InlineData(TipoCanal.Web)]
    [InlineData(TipoCanal.Whatsapp)]
    public async Task El_trabajo_registra_el_retiro_pendiente_lo_confirma_y_lo_borra(TipoCanal canal)
    {
        await AceptadoConRetiroPendienteAsync(canal);

        (await CompletarRetirosAsync()).Should().Be(1);

        _e.Prospectos.Consentimientos.Last().Should().Be((Conversacion.IdProspecto, false, Datos.VersionAviso));
        _e.Conversaciones.Retiros.Should().BeEmpty();
        _e.Publicador.Enviados.TakeLast(2)
            .First()
            .Contenido.Should()
            .StartWith("Registré el retiro de tu consentimiento.");
        Ultimo.Contenido.Should().Be(Datos.MenuBasico);
        Ultimo.HuellaSesion.Should().Be(canal == TipoCanal.Web ? Datos.Huella : null);
        (Ultimo.TelefonoCifrado is null).Should().Be(canal == TipoCanal.Web);
    }

    [Fact]
    public async Task Un_retiro_que_no_se_puede_registrar_queda_y_no_detiene_a_los_demas()
    {
        await AceptadoConRetiroPendienteAsync(TipoCanal.Web);
        // Un teléfono ilegible falla antes de llegar a MS-04.
        _e.Conversaciones.Agregar(
            RetiroPendiente.Anotar(new('b', 64), TipoCanal.Whatsapp, "AAAA", DateTimeOffset.UtcNow.AddDays(-30))
        );

        (await CompletarRetirosAsync()).Should().Be(1);

        _e.Conversaciones.Retiros.Should().ContainSingle().Which.Clave.Should().Be(new string('b', 64));
    }

    [Fact]
    public async Task Con_MS04_caido_el_retiro_sigue_pendiente()
    {
        await AceptadoConRetiroPendienteAsync(TipoCanal.Web);
        _e.Prospectos.Falla = new HttpRequestException("caído");

        (await CompletarRetirosAsync()).Should().Be(0);

        _e.Conversaciones.Retiros.Should().ContainSingle();
    }

    [Theory]
    [InlineData("Acepto")]
    [InlineData("retiro mi consentimiento")]
    public async Task El_siguiente_mensaje_completa_primero_el_retiro_pendiente(string texto)
    {
        await AceptadoConRetiroPendienteAsync(TipoCanal.Web);

        await _e.AtenderAsync(Datos.Recibido(texto, TipoCanal.Web));

        var registros = _e.Prospectos.Consentimientos.Select(c => c.Aceptado);
        registros.Should().Equal(texto == "Acepto" ? [true, false, true] : [true, false]);
        _e.Publicador.Enviados.Should()
            .ContainSingle(m => m.Contenido.StartsWith("Registré el retiro", StringComparison.Ordinal));
        _e.Conversaciones.Retiros.Should().BeEmpty();
        Conversacion.UltimoPaso.Should().Be(texto == "Acepto" ? Pasos.Menu : Pasos.Retirado);
    }

    [Fact]
    public async Task Sin_una_conversacion_con_aviso_el_retiro_pendiente_solo_se_borra()
    {
        _e.Prospectos.Falla = new HttpRequestException("caído");
        await AvisarFalloAsync(Datos.Recibido("retiro mi consentimiento"));
        _e.Prospectos.Falla = null;

        (await CompletarRetirosAsync()).Should().Be(1);

        _e.Conversaciones.Retiros.Should().BeEmpty();
        _e.Prospectos.Consentimientos.Should().BeEmpty();
        _e.Publicador.Enviados.Should().ContainSingle();
    }

    [Fact]
    public async Task En_una_conversacion_CERRADA_el_retiro_se_registra_y_se_confirma_sin_menu()
    {
        await AceptadoConRetiroPendienteAsync(TipoCanal.Web);
        Conversacion.Cerrar();

        (await CompletarRetirosAsync()).Should().Be(1);

        _e.Prospectos.Consentimientos.Last().Aceptado.Should().BeFalse();
        Ultimo.Contenido.Should().StartWith("Registré el retiro");
    }

    private async Task AceptadoConRetiroPendienteAsync(TipoCanal canal)
    {
        await _e.AtenderAsync(Datos.Recibido("hola", canal));
        await _e.AtenderAsync(Datos.Recibido("Acepto", canal));
        _e.Prospectos.Falla = new HttpRequestException("caído");
        // Sin MS-04 en WhatsApp no se sabe cuál es la conversación: el mismo anotado sirve para los dos canales.
        await AvisarFalloAsync(Datos.Recibido("retiro mi consentimiento", canal));
        _e.Prospectos.Falla = null;
    }

    private async Task<int> CompletarRetirosAsync()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<ICommandHandler<CompletarRetiroComando, bool>>(
            new CompletarRetiroManejador(_e.Conversaciones, _e.Prospectos, Datos.Cifrador, _e.Manejador())
        );
        servicios.AddSingleton<IConversacionRepositorio>(_e.Conversaciones);
        await using var proveedor = servicios.BuildServiceProvider();
        var manejador = new CompletarRetirosManejador(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<CompletarRetirosManejador>.Instance
        );
        return (await manejador.HandleAsync(new(), Cancelacion)).Valor;
    }

    private async Task<bool> AvisarFalloAsync(MensajeRecibido mensaje) =>
        (
            await new AvisarFalloManejador(
                _e.Conversaciones,
                _e.Prospectos,
                new Salida(_e.Publicador, _e.Prospectos, Datos.Cifrador, _e.Reloj),
                _e.Publicador,
                Datos.Cifrador,
                _e.Comprension
            ).HandleAsync(new(mensaje), Cancelacion)
        ).Valor;
}
