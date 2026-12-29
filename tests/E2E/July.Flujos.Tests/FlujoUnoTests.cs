using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Leads.Shared.Data;
using July.Services.Prospectos.Shared.Data;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Tests.Shared.Seguridad;

namespace July.Flujos.Tests;

/// <summary>CU-08 flujo 1, de punta a punta: MS-01 a MS-05 (la aceptación del asesor pasa por MS-12 y el panel).</summary>
[Collection(ColeccionPlataforma.Nombre)]
public sealed partial class FlujoUnoTests(Plataforma plataforma)
{
    private const string Bienvenida = "Hola, soy July.";
    private const string Menu = "¿En qué te ayudo?";
    private const string MenuBasico = "Información general.";
    private const string Necesidad = "Quiero un crédito de consumo";
    private const string Confirmacion = "¿Te interesa la línea Crédito de consumo?";
    private const string Seguimiento = "número de seguimiento";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("https://coop.july.prueba/inicio", null, "origen directo")]
    [InlineData("https://coop.july.prueba/?utm_campaign=NAVIDAD", Plataforma.Campana, "campaña NAVIDAD")]
    public async Task Web_del_primer_mensaje_al_numero_de_seguimiento(string pagina, string? campana, string origen)
    {
        await using var widget = await Widget.AbrirAsync(plataforma, pagina);

        var numero = await HastaElNumeroAsync(widget);

        var c = await ConversacionAsync(widget);
        c.Canal.Should().Be(TipoCanal.Web);
        c.CampanaCodigo.Should().Be(campana);
        c.NumeroSeguimiento.Should().Be(numero);
        (await LeadAsync(c.IdConversacion)).NumeroSeguimiento.Should().Be(numero);
        var prospecto = await ProspectoAsync(c.IdProspecto);
        prospecto.ConsentimientoAceptado.Should().BeTrue();
        // A10: en la web no hay con qué preguntar al core.
        prospecto.SocioConsultadoEn.Should().BeNull();
        prospecto.CondicionSocio.Should().Be(CondicionSocio.PorVerificar);
        await Plataforma.EsperarAsync(
            () => Avisos(RolColaborador.Marketing).Contains($"Nueva conversación por WEB: {origen}."),
            "marketing no recibió el aviso"
        );
        plataforma.TextosAMs03.Should().Contain(t => t.Contains(c.IdConversacion.ToString()));
    }

    [Fact]
    public async Task WhatsApp_con_campana_consulta_socio_no_duplica_y_no_deja_el_telefono_en_claro()
    {
        var prospectoWa = new Whatsapp(plataforma, "0987654321");
        const string Primero = "Hola";

        await prospectoWa.WebhookAsync(prospectoWa.Wamid(0), Primero, Plataforma.Campana);
        (await prospectoWa.EsperarAsync(Bienvenida)).Opciones.Should().Equal("Acepto", "No acepto");
        await prospectoWa.DecirAsync("Acepto", Menu);
        (await prospectoWa.DecirAsync(Necesidad, Confirmacion)).Opciones.Should().Equal("Sí", "No");
        var respuesta = await prospectoWa.DecirAsync("Sí", Seguimiento);
        var numero = Numero().Match(respuesta.Texto).Value;

        var c = await ConversacionPorSeguimientoAsync(numero);
        c.Canal.Should().Be(TipoCanal.Whatsapp);
        c.CampanaCodigo.Should().Be(Plataforma.Campana);
        (await LeadAsync(c.IdConversacion)).NumeroSeguimiento.Should().Be(numero);
        var prospecto = await ProspectoAsync(c.IdProspecto);
        prospecto.ConsentimientoAceptado.Should().BeTrue();
        prospecto.SocioConsultadoEn.Should().NotBeNull();
        var mensajes = c.Historial.Count;

        // Meta repite el primero y el último: el webhook responde bien y nada cambia.
        await prospectoWa.WebhookAsync(prospectoWa.Wamid(0), Primero, Plataforma.Campana);
        await prospectoWa.WebhookAsync(prospectoWa.Wamid(prospectoWa.UltimoEnviado), "Sí");
        await prospectoWa.DecirAsync("gracias", numero);

        (await ConversacionPorSeguimientoAsync(numero)).Historial.Should().HaveCount(mensajes + 2);
        (await ContarConversacionesAsync(c.IdProspecto)).Should().Be(1);
        await using (var alcance = plataforma.Leads.Services.CreateAsyncScope())
        {
            var leads = alcance.ServiceProvider.GetRequiredService<LeadsDbContext>().Leads;
            (await leads.CountAsync(l => l.IdProspecto == c.IdProspecto, Cancelacion)).Should().Be(1);
        }

        // Aceptación por el asesor: MS-12 solo asigna un lead precalificado, así que antes llega a la cita.
        var idAsesor = await plataforma.AsesorAsync("F1");
        var o = await plataforma.OportunidadAsync(
            prospectoWa,
            "F1",
            FlujoDosTests.Persona.Nueva("Paula Aceptada Ficticia", "paula.aceptada@correo.prueba"),
            saludar: false,
            numero
        );
        (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, idAsesor);
        await asesor.AceptarAsync(o);

        var codificado = Convert.ToBase64String(Encoding.ASCII.GetBytes("593987654321"));
        var oracle = await plataforma.VolcarOracleAsync();
        oracle.Should().Contain(numero, "el volcado debe incluir lo guardado");
        string[] todo =
        [
            oracle,
            await plataforma.VolcarRedisAsync(),
            string.Join('\n', plataforma.Broker.Select(e => e.Texto)),
            string.Join('\n', plataforma.Registros.Lineas),
        ];
        foreach (var donde in todo)
        {
            donde.Should().NotContain("987654321").And.NotContain(codificado);
        }
    }

    [Fact]
    public async Task Si_MS01_cierra_por_un_fallo_suyo_el_widget_retoma_sin_perder_ni_repetir()
    {
        await using var widget = await Widget.AbrirAsync(plataforma, "https://coop.july.prueba");
        await widget.DecirAsync("Hola", Bienvenida);
        var redis = plataforma.Canales.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        RedisKey salida = "ms01:salida:" + Convert.ToHexStringLower(widget.HuellaSesion);
        RedisKey aparte = salida.Append(":aparte");
        var cortes = Cortes();
        var espera = widget.EsperarAsync(Menu);

        // Con la salida convertida en texto, la lectura de MS-01 falla y cierra con InternalServerError.
        await redis.KeyRenameAsync(salida, aparte);
        await redis.StringSetAsync(salida, "rota");
        await Plataforma.EsperarAsync(() => Cortes() > cortes, "MS-01 no cortó la entrega");
        await redis.KeyRenameAsync(aparte, salida);
        await widget.EscribirAsync("Acepto");
        await espera;

        widget.Reconexiones.Should().BePositive();
        var guardadas = (await redis.StreamRangeAsync(salida)).Select(e => e.Id.ToString());
        widget.Entradas.Should().Equal(guardadas.Take(widget.Entradas.Count));

        int Cortes() =>
            plataforma.Registros.Lineas.Count(l => l.Contains("Se cortó la entrega web", StringComparison.Ordinal));
    }

    [Fact]
    public async Task El_rechazo_del_aviso_deja_el_menu_basico_sin_lead_y_sin_texto_a_MS03()
    {
        await using var widget = await Widget.AbrirAsync(plataforma, "https://coop.july.prueba");

        await widget.DecirAsync("Hola", Bienvenida);
        (await widget.DecirAsync("No acepto", MenuBasico)).Opciones.Should().Contain("Acepto");
        await widget.DecirAsync(Necesidad, MenuBasico);

        var c = await ConversacionAsync(widget);
        c.UltimoPaso.Should().Be(Pasos.MenuBasico);
        c.NumeroSeguimiento.Should().BeNull();
        (await ProspectoAsync(c.IdProspecto)).ConsentimientoAceptado.Should().BeFalse();
        await using var alcance = plataforma.Leads.Services.CreateAsyncScope();
        var leads = alcance.ServiceProvider.GetRequiredService<LeadsDbContext>().Leads;
        (await leads.AnyAsync(l => l.IdConversacion == c.IdConversacion, Cancelacion)).Should().BeFalse();
        plataforma.TextosAMs03.Should().NotContain(t => t.Contains(c.IdConversacion.ToString()));
    }

    [Fact]
    public async Task El_asesor_ve_el_historial_acepta_y_el_prospecto_recibe_lo_que_escribe()
    {
        await using var widget = await Widget.AbrirAsync(plataforma, "https://coop.july.prueba");
        await widget.DecirAsync("Hola", Bienvenida);
        await widget.DecirAsync("Acepto", Menu);
        await widget.DecirAsync("Quiero hablar con un asesor", "Avisé a un asesor");
        var c = await ConversacionAsync(widget);
        await Plataforma.EsperarAsync(
            () =>
                plataforma.Broker.Any(e =>
                    e.Clave == "ms02.conversacion-derivada"
                    && e.Cuerpo.GetProperty("idConversacion").GetGuid() == c.IdConversacion
                ),
            "no se publicó ConversacionDerivada"
        );
        using var asesor = Plataforma.Cliente(
            plataforma.Conversacion,
            TokensPrueba.Para(RolColaborador.Asesor, "ms02-conversacion")
        );
        var ruta = $"/v1/conversaciones/{c.IdConversacion}";

        var vista = await asesor.GetFromJsonAsync<JsonElement>(new Uri(ruta, UriKind.Relative), Cancelacion);
        vista
            .GetProperty("historial")
            .EnumerateArray()
            .Select(m => m.GetProperty("contenido").GetString())
            .Should()
            .Contain("Quiero hablar con un asesor");
        using var aceptada = await asesor.PostAsync(new Uri($"{ruta}/aceptacion", UriKind.Relative), null, Cancelacion);
        aceptada.StatusCode.Should().Be(HttpStatusCode.OK);
        using var escrito = await asesor.PostAsJsonAsync(
            new Uri($"{ruta}/mensajes", UriKind.Relative),
            new { idMensaje = Guid.NewGuid(), contenido = "Soy tu asesora, te ayudo." },
            Cancelacion
        );
        escrito.StatusCode.Should().Be(HttpStatusCode.OK);

        await widget.EsperarAsync("Soy tu asesora, te ayudo.");
        (await ConversacionAsync(widget)).Estado.Should().Be(EstadoConversacion.Derivada);
    }

    [Fact]
    public async Task El_retiro_del_consentimiento_queda_en_MS04_y_avisa_una_sola_vez_al_Delegado()
    {
        await using var widget = await Widget.AbrirAsync(plataforma, "https://coop.july.prueba");
        await widget.DecirAsync("Hola", Bienvenida);
        await widget.DecirAsync("Acepto", Menu);

        await widget.DecirAsync("Quiero retirar mi consentimiento", "Registré el retiro");
        await widget.EsperarAsync(MenuBasico);
        await widget.DecirAsync("Quiero retirar mi consentimiento", MenuBasico);

        var c = await ConversacionAsync(widget);
        c.UltimoPaso.Should().Be(Pasos.Retirado);
        (await ProspectoAsync(c.IdProspecto)).ConsentimientoAceptado.Should().BeFalse();
        var aviso = $"Retiro del consentimiento del prospecto {c.IdProspecto}.";
        await Plataforma.EsperarAsync(
            () => Avisos(RolColaborador.ProteccionDatos).Contains(aviso),
            "el Delegado no recibió el aviso"
        );
        Avisos(RolColaborador.ProteccionDatos).Count(a => a == aviso).Should().Be(1);
    }

    [GeneratedRegex("PJL-[2-9A-HJKMNP-Z]{8}")]
    private static partial Regex Numero();

    private static async Task<string> HastaElNumeroAsync(Interlocutor prospecto)
    {
        (await prospecto.DecirAsync("Hola", Bienvenida)).Opciones.Should().Equal("Acepto", "No acepto");
        await prospecto.DecirAsync("Acepto", Menu);
        (await prospecto.DecirAsync(Necesidad, Confirmacion)).Opciones.Should().Equal("Sí", "No");
        var respuesta = await prospecto.DecirAsync("Sí", Seguimiento);
        return Numero().Match(respuesta.Texto).Value;
    }

    private IEnumerable<string> Avisos(RolColaborador rol) =>
        plataforma
            .Broker.Where(e =>
                e.Clave == "ms13.enviar-aviso" && e.Cuerpo.GetProperty("rolDestino").GetString() == ValorCls.De(rol)
            )
            .Select(e => e.Cuerpo.GetProperty("contenido").GetString()!);

    private Task<Conversacion> ConversacionAsync(Widget widget) =>
        BuscarAsync(c => c.TokenSesionHash == widget.HuellaSesion);

    private Task<Conversacion> ConversacionPorSeguimientoAsync(string numero) =>
        BuscarAsync(c => c.NumeroSeguimiento == numero);

    /// <summary>MS-02 guarda y publica en la misma transacción: al llegar la respuesta ya está guardada.</summary>
    private async Task<Conversacion> BuscarAsync(System.Linq.Expressions.Expression<Func<Conversacion, bool>> cual)
    {
        await using var alcance = plataforma.Conversacion.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ConversacionDbContext>();
        return await contexto.Conversaciones.Include(c => c.Historial).SingleAsync(cual, Cancelacion);
    }

    private async Task<int> ContarConversacionesAsync(Guid prospecto)
    {
        await using var alcance = plataforma.Conversacion.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ConversacionDbContext>();
        return await contexto.Conversaciones.CountAsync(c => c.IdProspecto == prospecto, Cancelacion);
    }

    private async Task<July.Services.Leads.Models.Lead> LeadAsync(Guid conversacion)
    {
        await using var alcance = plataforma.Leads.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<LeadsDbContext>();
        return await contexto.Leads.SingleAsync(l => l.IdConversacion == conversacion, Cancelacion);
    }

    private async Task<July.Services.Prospectos.Models.Prospecto> ProspectoAsync(Guid id)
    {
        await using var alcance = plataforma.Prospectos.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ProspectosDbContext>();
        return await contexto.Prospectos.SingleAsync(p => p.IdProspecto == id, Cancelacion);
    }
}
