using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using July.Services.Agenda.Models;
using July.Services.Agenda.Shared.Data;
using July.Services.Conversaciones.Features.VencerPlazo.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Leads.Shared.Data;
using July.Services.Shared.Canales;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Precalificacion;
using July.Services.Simulaciones.Models;
using July.Services.Simulaciones.Shared.Data;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tests.Shared.Seguridad;
using Ficticios = July.Services.Prospectos.TestShared.Datos;
using Simulacion = July.Services.Simulaciones.Models.Simulacion;

namespace July.Flujos.Tests;

/// <summary>
/// CU-08 flujo 2, de punta a punta: MS-01 a MS-10. Cada prueba usa su propio teléfono y, si agenda, su agencia. Lo
/// guardado se lee en el servicio dueño del dato.
/// </summary>
[Collection(ColeccionPlataforma.Nombre)]
public sealed partial class FlujoDosTests(Plataforma plataforma)
{
    private const string Iniciar = "Iniciar mi solicitud";
    private const string Monto = "¿Cuánto necesitas?";
    private const string Nombres = "¿Cuáles son tus nombres";
    private const string Condiciones = "5000 a 24 meses para mercadería";
    private const string Cuota = "Tu cuota mensual sería de";
    private const string Resultado = "Resultado preliminar y no vinculante";
    private const string Horarios = "Estos son los horarios libres";
    private const string Reservada = "Tu cita quedó reservada";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Principal_por_WhatsApp_de_iniciar_la_solicitud_a_la_cita()
    {
        var hora = Manana(1, 10);
        await plataforma.PublicarAgenciaAsync("NORTE", "Agencia Norte", hora, Manana(1, 11));
        var prospecto = new Whatsapp(plataforma, "0977700001");
        var datos = Persona.Nueva("Ana Principal Ficticia", "ana.principal@correo.prueba");

        var numero = await HastaElLeadAsync(prospecto);
        await HastaConfirmadaAsync(prospecto, datos, "1400", telefonoAparte: false);
        (await prospecto.DecirAsync("Simular mi crédito", Cuota)).Texto.Should().Contain("244.82 USD");
        await prospecto.DecirAsync("Ver el costo total", "Costo total del crédito");
        await prospecto.DecirAsync("Comparar otro monto o plazo", "¿Qué monto y plazo");
        await prospecto.DecirAsync("4000 a 12 meses", "Compáralas");
        await prospecto.DecirAsync("Opción A", "Elegiste 5000.00 USD a 24 meses");
        await prospecto.DecirAsync("Precalificar", $"{Resultado}: apto.");
        await prospecto.DecirAsync("Ver documentos", "Esto es lo que debes preparar");
        await prospecto.DecirAsync("Agendar una cita", "¿En qué agencia");
        var libres = await prospecto.DecirAsync("Agencia Norte", Horarios);
        libres.Opciones[0].Should().Be(Opcion(hora, "Agencia Norte"));
        await prospecto.DecirAsync(libres.Opciones[0], Reservada);

        var c = await ConversacionAsync(numero);
        c.UltimoPaso.Should().Be(Pasos.CitaReservada);
        var solicitud = await SolicitudAsync(c.IdProspecto);
        solicitud.Estado.Should().Be(EstadoSolicitud.Confirmada);
        solicitud.LineaCodigo.Should().Be("CONSUMO");
        solicitud.Monto.Should().Be(5000);
        solicitud.Plazo.Should().Be(24);
        solicitud.IngresosMensuales.Should().Be(1400);
        var simulaciones = await SimulacionesAsync(solicitud.IdSolicitud);
        simulaciones.Select(s => (s.Monto, s.Plazo)).Should().Equal((5000m, 24), (4000m, 12));
        solicitud.IdSimulacionElegida.Should().Be(simulaciones[0].IdSimulacion);
        simulaciones[0].CuotaMensual.Should().Be(244.82m);
        simulaciones[0].Tasa.Should().Be(0.16m);

        // La precalificación y el lead llegan por evento.
        await Plataforma.EsperarAsync(
            async () => (await SolicitudAsync(c.IdProspecto)).Resultado == ResultadoPrecalificacion.Apto,
            "MS-06 no guardó la precalificación"
        );
        await Plataforma.EsperarAsync(
            async () => (await LeadAsync(c.IdConversacion)).Estado == EstadoLead.Precalificado,
            "MS-05 no precalificó el lead"
        );
        var lead = await LeadAsync(c.IdConversacion);
        lead.LineaCodigo.Should().Be("CONSUMO");
        var cita = (await CitasAsync(lead.IdLead)).Should().ContainSingle().Subject;
        cita.Agencia.Should().Be("NORTE");
        cita.FechaHora.Should().Be(hora);
        cita.Estado.Should().Be(EstadoCita.Reservada);

        await EventosAsync("ms05.lead-registrado", "idLead", lead.IdLead, 1);
        await EventosAsync("ms06.solicitud-confirmada", "idSolicitud", solicitud.IdSolicitud, 1);
        await EventosAsync("ms07.simulacion-calculada", "idSolicitud", solicitud.IdSolicitud, 2);
        await EventosAsync("ms06.escenario-elegido", "idSolicitud", solicitud.IdSolicitud, 1);
        await EventosAsync(PrecalificacionEmitida.Clave, "idSolicitud", solicitud.IdSolicitud, 1);
        await EventosAsync("ms05.lead-precalificado", "idLead", lead.IdLead, 1);
        await EventosAsync("ms10.cita-reservada", "idLead", lead.IdLead, 1);
        await Plataforma.EsperarAsync(
            () => Contenidos("ms13.enviar-aviso").Any(t => t.Contains("Agencia Norte", StringComparison.Ordinal)),
            "la agencia no recibió el aviso"
        );
    }

    [Fact]
    public async Task No_apto_la_alternativa_elegida_se_precalifica_otra_vez_y_cambia_el_resultado()
    {
        var prospecto = new Whatsapp(plataforma, "0977700002");
        var numero = await HastaElResultadoAsync(prospecto, "Beto Alternativa Ficticia", "400", "por ahora no es apto");
        var c = await ConversacionAsync(numero);
        await ResultadoGuardadoAsync(c.IdProspecto, ResultadoPrecalificacion.NoApto);
        var primera = (await SolicitudAsync(c.IdProspecto)).IdSimulacionElegida;

        await prospecto.DecirAsync("Elegir esta alternativa", "Elegiste 5000.00 USD a 48 meses");
        await prospecto.DecirAsync("Precalificar", $"{Resultado}: a revisar.");

        await ResultadoGuardadoAsync(c.IdProspecto, ResultadoPrecalificacion.ARevisar);
        var solicitud = await SolicitudAsync(c.IdProspecto);
        var elegida = (await SimulacionesAsync(solicitud.IdSolicitud)).Single(s =>
            s.IdSimulacion == solicitud.IdSimulacionElegida
        );
        elegida.IdSimulacion.Should().NotBe(primera!.Value);
        elegida.Origen.Should().Be(OrigenSimulacion.Sugerida);
        elegida.Plazo.Should().Be(48);
        var eventos = await EventosAsync(PrecalificacionEmitida.Clave, "idSolicitud", solicitud.IdSolicitud, 2);
        eventos.Select(e => e.GetProperty("resultado").GetString()).Should().Equal("NO_APTO", "A_REVISAR");
    }

    [Fact]
    public async Task A_revisar_da_numero_de_caso_y_abre_el_caso_para_el_Comite()
    {
        var prospecto = new Whatsapp(plataforma, "0977700003");

        var numero = await HastaElegidaAsync(prospecto, "Carla Revisión Ficticia", "700");
        var respuesta = await prospecto.DecirAsync("Precalificar", $"{Resultado}: a revisar.");

        var caso = Caso().Match(respuesta.Texto).Value;
        caso.Should().NotBeEmpty();
        var idProspecto = (await ConversacionAsync(numero)).IdProspecto;
        await ResultadoGuardadoAsync(idProspecto, ResultadoPrecalificacion.ARevisar);
        var solicitud = await SolicitudAsync(idProspecto);
        solicitud.NumeroCasoRevision.Should().Be(caso);
        var abierto = await EventosAsync("ms09.caso-revision-abierto", "idSolicitud", solicitud.IdSolicitud, 1);
        abierto[0].GetProperty("numeroCaso").GetString().Should().Be(caso);
    }

    [Fact]
    public async Task Cambiar_de_linea_borra_la_eleccion_y_el_resultado_y_simula_con_la_nueva()
    {
        var prospecto = new Whatsapp(plataforma, "0977700004");
        var numero = await HastaElResultadoAsync(prospecto, "Dario Línea Ficticia", "400", "por ahora no es apto");
        var c = await ConversacionAsync(numero);
        await ResultadoGuardadoAsync(c.IdProspecto, ResultadoPrecalificacion.NoApto);

        await prospecto.DecirAsync("Simular otra vez", "¿Qué monto y plazo");
        await prospecto.DecirAsync("Ver líneas de crédito", "Estas son las líneas vigentes");
        await prospecto.DecirAsync("Microcrédito", "Microcrédito: tasa de 18 % anual");

        var cambiada = await SolicitudAsync(c.IdProspecto);
        cambiada.LineaCodigo.Should().Be("MICRO");
        cambiada.IdSimulacionElegida.Should().BeNull();
        cambiada.Resultado.Should().BeNull();
        cambiada.NumeroCasoRevision.Should().BeNull();
        (await LeadAsync(c.IdConversacion)).LineaCodigo.Should().Be("MICRO");

        await prospecto.DecirAsync("Simular con esta línea", Cuota);
        await prospecto.DecirAsync("Seguir con esta simulación", "Elegiste 5000.00 USD a 24 meses");

        var solicitud = await SolicitudAsync(c.IdProspecto);
        var nueva = (await SimulacionesAsync(solicitud.IdSolicitud)).Single(s =>
            s.IdSimulacion == solicitud.IdSimulacionElegida
        );
        nueva.LineaCodigo.Should().Be("MICRO");
        nueva.Tasa.Should().Be(0.18m);
    }

    [Fact]
    public async Task Un_horario_que_otra_persona_toma_se_explica_y_se_ofrecen_los_libres()
    {
        var (primero, segundo) = (Manana(2, 9), Manana(2, 10));
        await plataforma.PublicarAgenciaAsync("SUR", "Agencia Sur", primero, segundo);
        var prospecto = new Whatsapp(plataforma, "0977700005");
        var numero = await HastaElResultadoAsync(prospecto, "Elena Horario Ficticia", "1400", "apto.");
        await prospecto.DecirAsync("Agendar una cita", "¿En qué agencia");
        var ofrecidos = await prospecto.DecirAsync("Agencia Sur", Horarios);
        ofrecidos.Opciones.Should().StartWith([Opcion(primero, "Agencia Sur"), Opcion(segundo, "Agencia Sur")]);

        var ajeno = Guid.NewGuid();
        using (
            var otra = Plataforma.Cliente(
                plataforma.Agenda,
                TokensPrueba.ParaServicio("ms02-conversacion", "ms10-agenda")
            )
        )
        {
            using var reserva = await otra.PostAsJsonAsync(
                new Uri("/v1/citas", UriKind.Relative),
                new
                {
                    idCita = Guid.NewGuid(),
                    idLead = ajeno,
                    agencia = "SUR",
                    fechaHora = primero,
                },
                Cancelacion
            );
            reserva.EnsureSuccessStatusCode();
        }

        await prospecto.DecirAsync(ofrecidos.Opciones[0], "Ese horario ya está reservado.");
        var libres = await prospecto.EsperarAsync(Horarios);
        libres.Opciones.Should().Equal(Opcion(segundo, "Agencia Sur"), "Otra agencia");
        await prospecto.DecirAsync(libres.Opciones[0], Reservada);

        var lead = await LeadAsync((await ConversacionAsync(numero)).IdConversacion);
        (await CitasAsync(lead.IdLead)).Should().ContainSingle().Which.FechaHora.Should().Be(segundo);
        (await CitasAsync(ajeno)).Should().ContainSingle().Which.FechaHora.Should().Be(primero);
    }

    [Fact]
    public async Task Abandono_una_sola_plantilla_y_la_respuesta_directa_sigue_donde_estaba()
    {
        const string Retoma = "Tu solicitud quedó a medias";
        var prospecto = new Whatsapp(plataforma, "0977700006");
        var numero = await HastaElLeadAsync(prospecto);
        await prospecto.DecirAsync(Iniciar, Monto);
        var c = await ConversacionAsync(numero);

        // Solo esta conversación envejece: el plazo se cumple sin esperar 15 minutos.
        await using (var alcance = plataforma.Conversacion.Services.CreateAsyncScope())
        {
            var hace = DateTimeOffset.UtcNow.AddMinutes(-16);
            (
                await alcance
                    .ServiceProvider.GetRequiredService<ConversacionDbContext>()
                    .Conversaciones.Where(x => x.IdConversacion == c.IdConversacion)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.FechaUltimaActividad, hace), Cancelacion)
            )
                .Should()
                .Be(1);
        }

        var vencer = ActivatorUtilities.CreateInstance<VencerPlazoManejador>(
            plataforma.Conversacion.Services,
            new OpcionesAbandono(TimeSpan.FromMinutes(15))
        );
        (await vencer.HandleAsync(new(), Cancelacion)).Valor.Should().Be(1);
        (await vencer.HandleAsync(new(), Cancelacion)).Valor.Should().Be(0);

        (await prospecto.EsperarAsync(Retoma)).Opciones.Should().Equal("Continuar");
        (await ConversacionAsync(numero)).Estado.Should().Be(EstadoConversacion.Abandonada);
        await EventosAsync("ms02.conversacion-abandonada", "idConversacion", c.IdConversacion, 1);

        await prospecto.DecirAsync(Condiciones, Nombres);

        var retomada = await ConversacionAsync(numero);
        retomada.Estado.Should().Be(EstadoConversacion.Activa);
        var solicitud = await SolicitudAsync(c.IdProspecto);
        solicitud.Monto.Should().Be(5000);
        solicitud.Plazo.Should().Be(24);
        await EventosAsync("ms02.conversacion-retomada", "idConversacion", c.IdConversacion, 1);
        Contenidos(EnviarMensaje.Clave).Count(t => t.Contains(Retoma, StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public async Task Un_mensaje_repetido_no_duplica_la_simulacion_la_precalificacion_ni_la_cita()
    {
        await plataforma.PublicarAgenciaAsync("ESTE", "Agencia Este", Manana(3, 9), Manana(3, 10));
        var prospecto = new Whatsapp(plataforma, "0977700007");
        var numero = await HastaElLeadAsync(prospecto);
        await HastaConfirmadaAsync(prospecto, Persona.Nueva("Fabián Repetido", "fabian@correo.prueba"), "1400", false);

        await DosVecesAsync(prospecto, "Simular mi crédito", Cuota);
        await prospecto.DecirAsync("Seguir con esta simulación", "Elegiste");
        await DosVecesAsync(prospecto, "Precalificar", $"{Resultado}: apto.");
        await prospecto.DecirAsync("Agendar una cita", "¿En qué agencia");
        var libres = await prospecto.DecirAsync("Agencia Este", Horarios);
        await DosVecesAsync(prospecto, libres.Opciones[0], Reservada);
        // Con esta respuesta ya se atendió todo lo anterior.
        await prospecto.DecirAsync("gracias", "Tu cita:");

        var c = await ConversacionAsync(numero);
        var solicitud = await SolicitudAsync(c.IdProspecto);
        (await SimulacionesAsync(solicitud.IdSolicitud)).Should().ContainSingle();
        (await CitasAsync(solicitud.IdLead)).Should().ContainSingle();
        await EventosAsync("ms07.simulacion-calculada", "idSolicitud", solicitud.IdSolicitud, 1);
        await EventosAsync(PrecalificacionEmitida.Clave, "idSolicitud", solicitud.IdSolicitud, 1);
        await EventosAsync("ms10.cita-reservada", "idLead", solicitud.IdLead, 1);
        c.Historial.Count(m => m.Emisor == Emisor.Prospecto && m.Contenido == "Simular mi crédito").Should().Be(1);
    }

    [Fact]
    public async Task La_cedula_el_telefono_y_el_correo_no_quedan_en_claro_en_ninguna_parte()
    {
        await plataforma.PublicarAgenciaAsync("OESTE", "Agencia Oeste", Manana(4, 9));
        await using var widget = await Widget.AbrirAsync(plataforma, "https://coop.july.prueba");
        var datos = Persona.Nueva("Gabriela Reservada Ficticia", "gabriela.reservada@correo.prueba");

        await HastaElLeadAsync(widget);
        await HastaConfirmadaAsync(widget, datos, "1473", telefonoAparte: true);
        await widget.DecirAsync("Simular mi crédito", Cuota);
        await widget.DecirAsync("Seguir con esta simulación", "Elegiste");
        await widget.DecirAsync("Precalificar", $"{Resultado}: apto.");
        await widget.DecirAsync("Agendar una cita", "¿En qué agencia");
        var libres = await widget.DecirAsync("Agencia Oeste", Horarios);
        await widget.DecirAsync(libres.Opciones[0], Reservada);

        var oracle = await plataforma.VolcarOracleAsync();
        oracle.Should().Contain(datos.Nombre, "el volcado debe incluir lo guardado");
        var broker = string.Join('\n', plataforma.Broker.Select(e => e.Texto));
        (string Donde, string Texto)[] volcados =
        [
            ("Oracle", oracle),
            ("Redis", await plataforma.VolcarRedisAsync()),
            ("el broker", broker),
            ("los registros", string.Join('\n', plataforma.Registros.Lineas)),
        ];
        string[] claros =
        [
            datos.Cedula,
            datos.Telefono[1..],
            datos.Correo,
            // El canal de WhatsApp de la prueba principal y las demás.
            "97770000",
        ];
        foreach (var (donde, texto) in volcados)
        {
            foreach (var claro in claros)
            {
                texto.Should().NotContain(claro, "no puede quedar en claro en {0}", donde);
            }
        }

        // Nada de identidad ni de ingresos llega a MS-03.
        var aMs03 = plataforma.TextosAMs03.Select(t => JsonElement.Parse(t).GetProperty("texto").GetString()!).ToList();
        aMs03.Should().NotBeEmpty();
        foreach (var claro in (string[])[datos.Cedula, datos.Telefono, datos.Correo, datos.Nombre, "1473"])
        {
            aMs03.Should().NotContain(t => t.Contains(claro));
        }

        // Lo que sí queda en claro, para que se vea: los ingresos (columna de MS-06, DAT-02) y los nombres tal como se
        // escribieron en el chat (mensaje.contenido de MS-02, DAT-02); MS-04 los guarda cifrados.
        (await plataforma.VolcarEsquemaAsync("ms06")).Should().Contain("1473");
        (await plataforma.VolcarEsquemaAsync("ms02")).Should().Contain(datos.Nombre);
        (await plataforma.VolcarEsquemaAsync("ms04")).Should().NotContain(datos.Nombre);
    }

    internal static DateTimeOffset Manana(int dias, int hora)
    {
        var fecha = DateTimeOffset.UtcNow.AddDays(dias);
        return new(fecha.Year, fecha.Month, fecha.Day, hora, 0, 0, TimeSpan.FromHours(-5));
    }

    internal static string Opcion(DateTimeOffset hora, string agencia) =>
        $"{hora.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} · {agencia}";

    internal static async Task<string> HastaElLeadAsync(Interlocutor prospecto)
    {
        await prospecto.DecirAsync("Hola", "Hola, soy July.");
        await prospecto.DecirAsync("Acepto", "¿En qué te ayudo?");
        await prospecto.DecirAsync("Quiero un crédito de consumo", "¿Te interesa la línea Crédito de consumo?");
        return Seguimiento().Match((await prospecto.DecirAsync("Sí", "número de seguimiento")).Texto).Value;
    }

    /// <summary>Pasos 1 a 36. Por WhatsApp el teléfono ya es el del canal y no se pregunta.</summary>
    internal static async Task HastaConfirmadaAsync(
        Interlocutor prospecto,
        Persona datos,
        string ingresos,
        bool telefonoAparte
    )
    {
        await prospecto.DecirAsync(Iniciar, Monto);
        await prospecto.DecirAsync(Condiciones, Nombres);
        await prospecto.DecirAsync(datos.Nombre, "número de cédula");
        await prospecto.DecirAsync(datos.Cedula, "correo electrónico");
        if (telefonoAparte)
        {
            await prospecto.DecirAsync(datos.Correo, "teléfono celular");
            await prospecto.DecirAsync(datos.Telefono, "¿Cuánto ganas al mes");
        }
        else
        {
            await prospecto.DecirAsync(datos.Correo, "¿Cuánto ganas al mes");
        }

        await prospecto.DecirAsync(ingresos, "¿A qué te dedicas?");
        // La propia cédula dentro de un texto libre: tampoco puede llegar en claro a MS-06.
        await prospecto.DecirAsync($"Tienda de abarrotes, RUC {datos.Cedula}", "Revisa que todo esté bien");
        await prospecto.DecirAsync("Todo está correcto", "Tu solicitud quedó confirmada");
    }

    [GeneratedRegex("REV-[0-9A-F]{10}", RegexOptions.IgnoreCase)]
    private static partial Regex Caso();

    [GeneratedRegex("PJL-[2-9A-HJKMNP-Z]{8}")]
    private static partial Regex Seguimiento();

    private static async Task<string> HastaElegidaAsync(Interlocutor prospecto, string nombre, string ingresos)
    {
        var numero = await HastaElLeadAsync(prospecto);
        var correo = $"{nombre.Split(' ')[0].ToLowerInvariant()}@correo.prueba";
        await HastaConfirmadaAsync(prospecto, Persona.Nueva(nombre, correo), ingresos, telefonoAparte: false);
        await prospecto.DecirAsync("Simular mi crédito", Cuota);
        await prospecto.DecirAsync("Seguir con esta simulación", "Elegiste 5000.00 USD a 24 meses");
        return numero;
    }

    private static async Task<string> HastaElResultadoAsync(
        Interlocutor prospecto,
        string nombre,
        string ingresos,
        string esperado
    )
    {
        var numero = await HastaElegidaAsync(prospecto, nombre, ingresos);
        (await prospecto.DecirAsync("Precalificar", Resultado)).Texto.Should().Contain(esperado);
        return numero;
    }

    private static async Task<T> LeerAsync<TContexto, T>(
        Microsoft.AspNetCore.Builder.WebApplication servicio,
        Func<TContexto, Task<T>> leer
    )
        where TContexto : DbContext
    {
        await using var alcance = servicio.Services.CreateAsyncScope();
        return await leer(alcance.ServiceProvider.GetRequiredService<TContexto>());
    }

    /// <summary>El webhook repetido y, además, el evento de MS-01 entregado otra vez con otro identificador.</summary>
    private async Task DosVecesAsync(Whatsapp prospecto, string texto, string esperado)
    {
        var antes = plataforma.Broker.Count(e => e.Clave == MensajeRecibido.Clave);
        await prospecto.DecirAsync(texto, esperado);
        var original = plataforma.Broker.Where(e => e.Clave == MensajeRecibido.Clave).Skip(antes).Single();

        await prospecto.WebhookAsync(prospecto.Wamid(prospecto.UltimoEnviado), texto);
        await plataforma.PublicarAsync(MensajeRecibido.Clave, Guid.NewGuid(), original.Cuerpo);
    }

    /// <summary>Espera los eventos y comprueba que son exactamente esos.</summary>
    private async Task<IReadOnlyList<JsonElement>> EventosAsync(string clave, string campo, Guid id, int cuantos)
    {
        List<JsonElement> Buscar() =>
            [
                .. plataforma
                    .Broker.Where(e => e.Clave == clave && e.Cuerpo.GetProperty(campo).GetGuid() == id)
                    .Select(e => e.Cuerpo),
            ];
        await Plataforma.EsperarAsync(() => Buscar().Count >= cuantos, $"faltan eventos {clave}");
        var eventos = Buscar();
        eventos.Should().HaveCount(cuantos, clave);
        return eventos;
    }

    private Task ResultadoGuardadoAsync(Guid idProspecto, ResultadoPrecalificacion resultado) =>
        Plataforma.EsperarAsync(
            async () => (await SolicitudAsync(idProspecto)).Resultado == resultado,
            $"MS-06 no guardó {resultado}"
        );

    private IEnumerable<string> Contenidos(string clave) =>
        plataforma.Broker.Where(e => e.Clave == clave).Select(e => e.Cuerpo.GetProperty("contenido").GetString()!);

    private Task<Conversacion> ConversacionAsync(string numero) =>
        LeerAsync<ConversacionDbContext, Conversacion>(plataforma.Conversacion, db =>
            db.Conversaciones.Include(c => c.Historial).SingleAsync(c => c.NumeroSeguimiento == numero)
        );

    private Task<SolicitudCredito> SolicitudAsync(Guid idProspecto) =>
        LeerAsync<SolicitudDbContext, SolicitudCredito>(plataforma.Solicitud, db =>
            db.Solicitudes.SingleAsync(s => s.IdProspecto == idProspecto)
        );

    private Task<List<Simulacion>> SimulacionesAsync(Guid idSolicitud) =>
        LeerAsync<SimulacionDbContext, List<Simulacion>>(plataforma.Simulacion, db =>
            db.Simulaciones.Where(s => s.IdSolicitud == idSolicitud).OrderBy(s => s.CalculadaEn).ToListAsync()
        );

    private Task<July.Services.Leads.Models.Lead> LeadAsync(Guid conversacion) =>
        LeerAsync<LeadsDbContext, July.Services.Leads.Models.Lead>(plataforma.Leads, db =>
            db.Leads.SingleAsync(l => l.IdConversacion == conversacion)
        );

    private Task<List<Cita>> CitasAsync(Guid idLead) =>
        LeerAsync<AgendaDbContext, List<Cita>>(plataforma.Agenda, db =>
            db.Citas.Where(c => c.IdLead == idLead).ToListAsync()
        );

    internal sealed record Persona(string Nombre, string Cedula, string Correo, string Telefono)
    {
        public static Persona Nueva(string nombre, string correo) =>
            new(nombre, Ficticios.Cedula(), correo, Ficticios.Telefono());
    }
}
