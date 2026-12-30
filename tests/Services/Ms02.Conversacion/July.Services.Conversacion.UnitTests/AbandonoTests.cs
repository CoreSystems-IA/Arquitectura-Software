using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.TraspasarLead.V1;
using July.Services.Conversaciones.Features.VencerPlazo.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>C0 y CU-08 flujo 2, A5 y pasos 24e a 33e.</summary>
public sealed partial class AtenderMensajeTests
{
    private static readonly TimeSpan Plazo = TimeSpan.FromMinutes(15);

    private readonly RegistroEnMemoria<AbandonarConversacionManejador> _avisos = new();
    private readonly RegistroEnMemoria<VencerPlazoManejador> _fallos = new();

    [Fact]
    public async Task A5_al_cumplirse_el_plazo_marca_publica_y_envia_la_retoma_una_sola_vez()
    {
        PublicarRetoma();
        await CapturaAsync();
        SembrarSocio();
        var ultima = Conversacion.FechaUltimaActividad;

        _e.Reloj.Fijo = ultima + Plazo - TimeSpan.FromSeconds(1);
        (await VencerAsync()).Should().Be(0);
        _e.Reloj.Fijo = ultima + Plazo;
        (await VencerAsync()).Should().Be(1);
        _e.Reloj.Fijo = ultima + TimeSpan.FromDays(1);
        (await VencerAsync()).Should().Be(0);

        Conversacion.Estado.Should().Be(EstadoConversacion.Abandonada);
        (Conversacion.UltimoPaso, Conversacion.CampoPorCorregir).Should().Be((Pasos.Condiciones, CampoSolicitud.Monto));
        _e.Publicador.Eventos.OfType<ConversacionAbandonada>()
            .Should()
            .ContainSingle()
            .Which.UltimoPaso.Should()
            .Be(Pasos.Condiciones);
        var retoma = _e.Publicador.Enviados.Where(m => m.Tipo == TipoMensaje.Plantilla).Should().ContainSingle().Which;
        retoma.Contenido.Should().Be("Hola, Ana. ¿Seguimos?");
        retoma.Opciones.Should().Equal("Sí, continuar");
        retoma.TelefonoCifrado.Should().NotBeNull().And.NotContain(Datos.Telefono);
        Conversacion.Historial[^1].Tipo.Should().Be(TipoMensaje.Plantilla);
    }

    [Fact]
    public async Task A5_en_la_web_y_sin_nombre_saluda_de_nuevo_a_la_sesion()
    {
        PublicarRetoma();
        foreach (var texto in new[] { "hola", "Acepto" })
        {
            await _e.AtenderAsync(Datos.Recibido(texto, TipoCanal.Web));
        }

        await VencidaAsync();

        Ultimo.Contenido.Should().Be("Hola, de nuevo. ¿Seguimos?");
        (Ultimo.HuellaSesion, Ultimo.TelefonoCifrado).Should().Be((Datos.Huella, null));
    }

    [Theory]
    [InlineData(Pasos.Inicio, false)]
    [InlineData(Pasos.Aviso, false)]
    [InlineData(Pasos.MenuBasico, false)]
    [InlineData(Pasos.Retirado, false)]
    [InlineData(Pasos.Derivada, false)]
    [InlineData(Pasos.Traspasada, false)]
    [InlineData(Pasos.CitaReservada, false)]
    [InlineData(Pasos.Menu, true)]
    [InlineData(Pasos.ConfirmarLinea, true)]
    [InlineData(Pasos.ElegirLinea, true)]
    [InlineData(Pasos.Registrado, true)]
    [InlineData(Pasos.Condiciones, true)]
    [InlineData(Pasos.Identidad, true)]
    [InlineData(Pasos.DatosSocio, true)]
    [InlineData(Pasos.Ingresos, true)]
    [InlineData(Pasos.Resumen, true)]
    [InlineData(Pasos.Correccion, true)]
    [InlineData(Pasos.Confirmada, true)]
    [InlineData(Pasos.Simulada, true)]
    [InlineData(Pasos.OtroEscenario, true)]
    [InlineData(Pasos.Comparacion, true)]
    [InlineData(Pasos.Elegida, true)]
    [InlineData(Pasos.Lineas, true)]
    [InlineData(Pasos.LineaCambiada, true)]
    [InlineData(Pasos.Resultado, true)]
    [InlineData(Pasos.NoApto, true)]
    [InlineData(Pasos.Documentos, true)]
    [InlineData(Pasos.Agencias, true)]
    [InlineData(Pasos.Horarios, true)]
    public async Task A5_solo_corre_el_plazo_donde_July_espera_respuesta(string paso, bool corre)
    {
        await RegistradoAsync();
        Conversacion.GuardarAvance(paso);

        (await VencidaAsync()).Should().Be(corre ? 1 : 0);
    }

    [Fact]
    public async Task A5_una_derivada_no_se_abandona()
    {
        await RegistradoAsync();
        Conversacion.Traspasar(Guid.NewGuid());

        (await VencidaAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Hola, {valorSinPublicar}.")]
    public async Task A5_sin_plantilla_o_sin_un_valor_se_marca_igual_y_no_envia(string? texto)
    {
        if (texto is not null)
        {
            PublicarRetoma(texto);
        }

        await CapturaAsync();
        var enviados = _e.Publicador.Enviados.Count();

        (await VencidaAsync()).Should().Be(1);

        Conversacion.Estado.Should().Be(EstadoConversacion.Abandonada);
        _e.Publicador.Enviados.Should().HaveCount(enviados);
        _e.Publicador.Eventos.OfType<ConversacionAbandonada>().Should().ContainSingle();
        _avisos.Mensajes.Should().ContainSingle().Which.Should().NotContain(Datos.Telefono);
    }

    [Fact]
    public async Task A5_el_fallo_de_una_no_detiene_a_las_demas_ni_a_los_lotes_siguientes()
    {
        var antes = DateTimeOffset.UtcNow.AddHours(-1);
        for (var i = 0; i < (2 * VencerPlazoManejador.Lote) + 5; i++)
        {
            var c = Models.Conversacion.Abrir(Guid.NewGuid(), TipoCanal.Web, new byte[32], antes.AddSeconds(i));
            c.GuardarAvance(Pasos.Menu);
            _e.Conversaciones.Agregar(c);
        }

        _e.Conversaciones.Rota = _e.Conversaciones.Conversaciones[0].IdConversacion;

        (await VencerAsync()).Should().Be((2 * VencerPlazoManejador.Lote) + 4);

        _fallos.Mensajes.Should().ContainSingle().Which.Should().NotContain("rota");
    }

    [Fact]
    public async Task A5_si_otra_peticion_gana_no_cuenta_como_abandonada()
    {
        await CapturaAsync();
        _e.Conversaciones.Choca = true;

        (await VencidaAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData("hola")]
    [InlineData("¡Buenas tardes!")]
    [InlineData("Sí, continuar")]
    public async Task Paso_33e_un_saludo_o_la_opcion_de_la_plantilla_repiten_la_pregunta(string texto)
    {
        PublicarRetoma();
        await EnPasoAsync(Pasos.Identidad, CampoSolicitud.Nombres);
        await VencidaAsync();

        await DecirleAsync(texto);

        Conversacion.Estado.Should().Be(EstadoConversacion.Activa);
        (Conversacion.UltimoPaso, Conversacion.CampoPorCorregir).Should().Be((Pasos.Identidad, CampoSolicitud.Nombres));
        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Be("Sigamos donde lo dejamos.");
        Ultimo.Contenido.Should().Contain("nombres");
        _e.Prospectos.Identidad.Should().BeEmpty();
        _e.Publicador.Eventos.OfType<ConversacionRetomada>()
            .Should()
            .ContainSingle()
            .Which.UltimoPaso.Should()
            .Be(Pasos.Identidad);

        // Otro abandono, otra retoma.
        await VencidaAsync();
        _e.Publicador.Enviados.Count(m => m.Tipo == TipoMensaje.Plantilla).Should().Be(2);
    }

    [Fact]
    public async Task A5_la_respuesta_directa_a_la_pregunta_pendiente_no_se_pierde()
    {
        PublicarRetoma();
        await CapturaAsync();
        await VencidaAsync();
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, 5000, 24);

        await DecirleAsync("5000 a 24 meses");

        _e.Solicitudes.Datos[CampoSolicitud.Monto].Should().Be("5000");
        _e.Solicitudes.Datos[CampoSolicitud.Plazo].Should().Be("24");
        Conversacion.Estado.Should().Be(EstadoConversacion.Activa);
        _e.Publicador.Eventos.OfType<ConversacionRetomada>().Should().ContainSingle();
    }

    [Theory]
    [InlineData("Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData("Hablar con un asesor", Pasos.Derivada)]
    public async Task A5_al_retomar_siguen_el_retiro_y_el_asesor(string texto, string paso)
    {
        _e.Plantillas.Plantillas.Add(
            Datos.Plantilla(TipoPlantilla.Retoma, "¿Seguimos?", opciones: ["Sí, continuar", "Hablar con un asesor"])
        );
        await EnPasoAsync(Pasos.Identidad, CampoSolicitud.Nombres);
        await VencidaAsync();

        await DecirleAsync(texto);

        (Conversacion.Estado, Conversacion.UltimoPaso).Should().Be((EstadoConversacion.Activa, paso));
    }

    [Fact]
    public async Task A5_un_audio_al_volver_repite_la_pregunta()
    {
        await CapturaAsync();
        await VencidaAsync();

        await _e.AtenderAsync(Datos.Recibido(string.Empty, tipo: TipoMensaje.Audio));

        (Conversacion.Estado, Conversacion.UltimoPaso).Should().Be((EstadoConversacion.Activa, Pasos.Condiciones));
        Ultimo.Contenido.Should().Contain("¿Cuánto necesitas?");
    }

    [Fact]
    public async Task A5_la_asignacion_de_un_asesor_traspasa_una_abandonada()
    {
        await CapturaAsync();
        await VencidaAsync();
        var manejador = new TraspasarLeadManejador(
            _e.Conversaciones,
            new Salida(_e.Publicador, _e.Prospectos, Datos.Cifrador, TimeProvider.System),
            _e.Publicador
        );

        var avisados = _e.Publicador.Enviados.Count();

        await manejador.HandleAsync(new(Conversacion.IdConversacion, Guid.NewGuid()), Cancelacion);

        Conversacion.Estado.Should().Be(EstadoConversacion.Derivada);
        // Paso 23: el prospecto se entera aunque hubiera dejado el flujo 2 a medias.
        _e.Publicador.Enviados.Skip(avisados).Should().ContainSingle().Which.Contenido.Should().Contain("asesor");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("00:05:00")]
    public void El_tiempo_de_abandono_por_defecto_o_configurado_se_acepta(string? valor)
    {
        var builder = ConTiempo(valor);

        builder.AddConversacionTemporizadores();

        builder
            .Services.Select(s => s.ImplementationInstance)
            .OfType<OpcionesAbandono>()
            .Single()
            .TiempoAbandono.Should()
            .Be(valor is null ? Plazo : TimeSpan.FromMinutes(5));
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:01:00")]
    [InlineData("15")]
    public void Un_tiempo_de_abandono_no_valido_impide_arrancar(string valor)
    {
        var builder = ConTiempo(valor);

        var registrar = () => builder.AddConversacionTemporizadores();

        registrar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task C0_una_opcion_ofrecida_no_pasa_por_MS03()
    {
        await ResultadoAsync();
        _e.Comprension.Respuesta = new(Intencion.HablarConAsesor, null);
        var aMs03 = _e.Comprension.Textos.Count;

        await DecirleAsync("Agendar una cita");

        Conversacion.UltimoPaso.Should().Be(Pasos.Agencias);
        _e.Comprension.Textos.Should().HaveCount(aMs03);

        // El texto libre sigue yendo a MS-03.
        await DecirleAsync("mejor que me atienda alguien");
        _e.Comprension.Textos.Should().HaveCount(aMs03 + 1);
        Conversacion.UltimoPaso.Should().Be(Pasos.Derivada);
    }

    [Theory]
    [InlineData("Hablar con un asesor", Pasos.Derivada)]
    [InlineData("Quiero retirar mi consentimiento", Pasos.Retirado)]
    public async Task C0_el_asesor_ofrecido_y_el_retiro_siguen_sin_MS03(string texto, string paso)
    {
        await NoAptoAsync();
        var aMs03 = _e.Comprension.Textos.Count;

        await DecirleAsync(texto);

        Conversacion.UltimoPaso.Should().Be(paso);
        // El retiro escrito a mano no es una opción ofrecida: MS-03 lo lee.
        _e.Comprension.Textos.Should().HaveCount(aMs03 + (paso == Pasos.Retirado ? 1 : 0));
    }

    [Fact]
    public async Task C0_tras_la_plantilla_la_opcion_anterior_sigue_siendo_elegible()
    {
        PublicarRetoma();
        await ResultadoAsync();
        await VencidaAsync();
        _e.Comprension.Respuesta = new(Intencion.HablarConAsesor, null);

        await DecirleAsync("Agendar una cita");

        Conversacion.UltimoPaso.Should().Be(Pasos.Agencias);
    }

    [Fact]
    public async Task C0_la_alternativa_ya_elegida_no_se_vuelve_a_ofrecer()
    {
        await NoAptoAsync();
        await DecirleAsync("Elegir esta alternativa");
        _e.Precalificaciones.Respuesta = new(ResultadoPrecalificacion.NoApto, 900, "Edad.");
        await DecirleAsync("Precalificar");

        await DecirleAsync("mmm");

        Ultimo.Opciones.Should().Equal("Simular otra vez", "Hablar con un asesor");
    }

    [Fact]
    public async Task C0_el_reintento_de_elegir_la_alternativa_termina_en_2_52()
    {
        await NoAptoAsync();

        // MS-06 ya la tiene y la conversación no se guardó.
        _e.Solicitudes.Elegida = _e.Simulaciones.Guardadas.Single(s => s.Origen == "SUGERIDA").IdSimulacion;
        await DecirleAsync("Elegir esta alternativa");

        Conversacion.UltimoPaso.Should().Be(Pasos.Elegida);
    }

    [Theory]
    [InlineData("hola", false)]
    [InlineData("Iniciar mi solicitud", true)]
    public async Task C0_una_cita_pasada_no_se_recuerda_como_vigente_y_se_puede_agendar_otra(
        string texto,
        bool desdeElMenu
    )
    {
        await HorariosAsync();
        await DecirleAsync(HorarioDiez);
        if (desdeElMenu)
        {
            Conversacion.GuardarAvance(Pasos.Menu);
        }

        _e.Reloj.Fijo = AgendaDoble.Diez.AddMinutes(1);
        await DecirleAsync(texto);

        Ultimo.Contenido.Should().Contain("05/01/2027 10:00").And.Contain("ya pasó");
        Ultimo.Opciones.Should().Equal("Agendar una cita", "Hablar con un asesor");
        await DecirleAsync("Agendar una cita");
        Conversacion.UltimoPaso.Should().Be(Pasos.Agencias);
    }

    [Fact]
    public async Task C0_sin_ninguna_cita_en_2_86_ofrece_agendar()
    {
        await CapturaAsync();
        Conversacion.GuardarAvance(Pasos.CitaReservada);

        await DecirleAsync("Volver");

        Ultimo.Opciones.Should().Equal("Agendar una cita", "Hablar con un asesor");
        Conversacion.UltimoPaso.Should().Be(Pasos.Documentos);
    }

    private static HostApplicationBuilder ConTiempo(string? valor)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection([new("Conversacion:TiempoAbandono", valor)]);
        return builder;
    }

    private void PublicarRetoma(string texto = "Hola, {nombre}. ¿Seguimos?") =>
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(TipoPlantilla.Retoma, texto, opciones: "Sí, continuar"));

    /// <summary>Pasado el plazo; después vuelve el reloj real.</summary>
    private async Task<int> VencidaAsync()
    {
        _e.Reloj.Fijo = Conversacion.FechaUltimaActividad + Plazo;
        var abandonadas = await VencerAsync();
        _e.Reloj.Fijo = null;
        return abandonadas;
    }

    private async Task<int> VencerAsync()
    {
        var servicios = new ServiceCollection()
            .AddSingleton<IConversacionRepositorio>(_e.Conversaciones)
            .AddSingleton<IPlantillaRepositorio>(_e.Plantillas)
            .AddSingleton<IParametroRepositorio>(_e.Parametros)
            .AddSingleton<IProspectos>(_e.Prospectos)
            .AddSingleton<IEventPublisher>(_e.Publicador)
            .AddSingleton(Datos.Cifrador)
            .AddSingleton<TimeProvider>(_e.Reloj)
            .AddSingleton<ILogger<AbandonarConversacionManejador>>(_avisos)
            .AddScoped<Salida>()
            .AddScoped<ICommandHandler<AbandonarConversacionComando, bool>, AbandonarConversacionManejador>();
        await using var proveedor = servicios.BuildServiceProvider();
        var manejador = new VencerPlazoManejador(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            _e.Reloj,
            new(Plazo),
            _fallos
        );
        return (await manejador.HandleAsync(new(), Cancelacion)).Valor;
    }
}
