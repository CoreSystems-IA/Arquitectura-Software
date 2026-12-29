using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using July.BuildingBlocks.Persistence.Oracle.Inbox;
using July.Panel.Bff.Features.TiempoReal;
using July.Panel.Bff.Shared;
using July.Services.Agenda.Models;
using July.Services.Agenda.Shared.Data;
using July.Services.Asignacion.Shared.Data;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Shared.Clients;
using July.Services.Shared.Agenda;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tests.Shared.Seguridad;

namespace July.Flujos.Tests;

/// <summary>
/// CU-08 flujo 3, de punta a punta: MS-01 a MS-14 y el BFF. Lo del colaborador va por el panel y lo del prospecto
/// por WhatsApp o la web. Cada prueba usa su teléfono y su agencia, donde registra a sus asesores.
/// </summary>
[Collection(ColeccionPlataforma.Nombre)]
public sealed class FlujoTresTests(Plataforma plataforma)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Principal_del_lead_precalificado_al_desembolso()
    {
        var idAsesor = await plataforma.AsesorAsync("T1");
        var o = await plataforma.OportunidadAsync("T1", "0966600001", "Hilda Principal Ficticia");

        (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, idAsesor);
        using var jefe = plataforma.Colaborador(RolColaborador.JefeComercial);
        var vista = await asesor.LeadAsync(
            o.IdLead,
            v => v.Texto("lead", "idCrm") is not null && v.Texto("ficha", "prioridad") == "CALIENTE",
            "faltan la prioridad o el identificador del CRM"
        );
        vista.Texto("ficha", "cedula").Should().Be(o.Datos.Cedula);
        vista.Texto("ficha", "resultado").Should().Be("APTO");
        var idCrm = vista.Texto("lead", "idCrm")!;
        await asesor.AvisoAsync("Se te asignó el lead", o.IdLead.ToString());

        await asesor.AceptarAsync(o);
        (await ConversacionAsync(o.IdConversacion)).Estado.Should().Be(EstadoConversacion.Derivada);

        var idCita = await asesor.ProgramarRecordatorioAsync(o);
        await plataforma.AdelantarRecordatorioAsync(idCita);
        var recordatorio = await o.Prospecto.EsperarAsync(Plataforma.Recordatorio);
        recordatorio.Opciones.Should().Equal("Confirmo", "Cambiar la cita");
        recordatorio.Texto.Should().Contain(o.NombreAgencia);
        await o.Prospecto.DecirAsync("Confirmo", "Tu asistencia quedó confirmada");

        using var agencia = plataforma.Colaborador(RolColaborador.Agencia, agencia: o.Agencia);
        await agencia.AvisoAsync("Cita confirmada", o.NombreAgencia);
        await plataforma.LlegarHoraDeLaCitaAsync(idCita);
        await agencia.HacerAsync(HttpMethod.Post, $"citas/{idCita}/atencion");
        (await CitaAsync(idCita)).Estado.Should().Be(EstadoCita.Atendida);
        await asesor.AvisoAsync(o.IdLead.ToString(), "atendido en la agencia");

        await plataforma.DesembolsarAsync(o, asesor);

        var cerrado = await jefe.LeadAsync(
            o.IdLead,
            v => v.Texto("lead", "estado") == "DESEMBOLSADO",
            "el lead no quedó DESEMBOLSADO"
        );
        cerrado.Texto("lead", "idCrm").Should().Be(idCrm);
        await Plataforma.EsperarAsync(
            async () => (await ConversacionAsync(o.IdConversacion)).Estado == EstadoConversacion.Cerrada,
            "la conversación no se cerró"
        );
        Crm.Registros[idCrm].Estado.Should().Be(EstadoLead.Desembolsado);

        // La bitácora cuenta el recorrido en orden y su cadena de huellas verifica.
        using var delegado = plataforma.Colaborador(RolColaborador.ProteccionDatos);
        (string Atributo, string Valor)[] hechos =
        [
            ("estado", "PRECALIFICADO"),
            ("ficha", "GENERADA"),
            ("crm", "SINCRONIZADO"),
            ("estado", "ASIGNADO"),
            ("estado", "EN_GESTION"),
            ("recordatorio", "VENCIDO"),
            ("estado", "CONFIRMADA"),
            ("estado", "ATENDIDA"),
            ("estado", "EN_RESOLUCION"),
            ("estado", "APROBADA"),
            ("estado", "DESEMBOLSADO"),
        ];
        var recorrido = new List<(string, string?)>();
        await Plataforma.EsperarAsync(
            async () =>
            {
                recorrido =
                [
                    .. (await delegado.LeerAsync($"recorrido/{o.IdLead}"))
                        .EnumerateArray()
                        .Select(e => (e.GetProperty("atributo").GetString()!, e.GetProperty("valorNuevo").GetString())),
                ];
                return recorrido.Contains(("estado", "DESEMBOLSADO"));
            },
            "la bitácora no llegó al cierre"
        );
        var siguiente = 0;
        foreach (var (atributo, valor) in recorrido)
        {
            if (siguiente < hechos.Length && (atributo, valor) == hechos[siguiente])
            {
                siguiente++;
            }
        }

        siguiente
            .Should()
            .Be(
                hechos.Length,
                "el recorrido fue: {0}",
                string.Join(", ", recorrido.Select(r => $"{r.Item1}={r.Item2}"))
            );
        var cadena = await delegado.LeerAsync("bitacora/verificacion");
        cadena.GetProperty("integra").GetBoolean().Should().BeTrue(cadena.ToString());
    }

    [Fact]
    public async Task Si_vence_el_plazo_se_reasigna_y_el_primero_deja_de_ver_el_lead()
    {
        Guid[] asesores = [await plataforma.AsesorAsync("T2"), await plataforma.AsesorAsync("T2")];
        var o = await plataforma.OportunidadAsync("T2", "0966600002", "Iván Plazo Ficticio");
        var primero = await plataforma.AsignadoAsync(o);
        asesores.Should().Contain(primero);
        using var antes = plataforma.Colaborador(RolColaborador.Asesor, primero);
        await antes.LeadAsync(o.IdLead, _ => true, "el primer asesor no ve su lead");

        await using (var alcance = plataforma.Asignacion.Services.CreateAsyncScope())
        {
            var hace = DateTimeOffset.UtcNow.AddSeconds(-1);
            (
                await alcance
                    .ServiceProvider.GetRequiredService<AsignacionDbContext>()
                    .Asignaciones.Where(a => a.IdLead == o.IdLead)
                    .ExecuteUpdateAsync(
                        u => u.SetProperty(a => a.VenceEn, hace).SetProperty(a => a.ProximoIntentoEn, hace),
                        Cancelacion
                    )
            )
                .Should()
                .Be(1);
        }

        var segundo = await plataforma.AsignadoAsync(o, menos: primero);
        segundo.Should().Be(asesores.Single(a => a != primero));
        using var despues = plataforma.Colaborador(RolColaborador.Asesor, segundo);
        await despues.LeadAsync(o.IdLead, _ => true, "el segundo asesor no ve el lead");
        await despues.AvisoAsync("Se te asignó el lead", o.IdLead.ToString());
        using var jefe = plataforma.Colaborador(RolColaborador.JefeComercial);
        await jefe.AvisoAsync(o.IdLead.ToString(), "se reasignó");
        await Plataforma.EsperarAsync(
            async () =>
            {
                using var respuesta = await antes.GetAsync(
                    new Uri($"/v1/panel/leads/{o.IdLead}", UriKind.Relative),
                    Cancelacion
                );
                return respuesta.StatusCode == HttpStatusCode.NotFound;
            },
            "el primer asesor sigue viendo el lead"
        );
        (await antes.LeerAsync("leads"))
            .GetProperty("leads")
            .EnumerateArray()
            .Select(l => l.GetProperty("idLead").GetGuid())
            .Should()
            .NotContain(o.IdLead);
        plataforma
            .Broker.Count(e =>
                e.Clave == "ms12.plazo-atencion-vencido" && e.Cuerpo.GetProperty("idLead").GetGuid() == o.IdLead
            )
            .Should()
            .Be(1);
    }

    [Fact]
    public async Task Con_el_CRM_caido_queda_pendiente_avisa_al_jefe_y_el_reintento_sincroniza_una_vez()
    {
        var idAsesor = await plataforma.AsesorAsync("T3");
        var opciones = plataforma.Entrega.Services.GetRequiredService<IOptions<OpcionesCrmSimulado>>().Value;
        using var jefe = plataforma.Colaborador(RolColaborador.JefeComercial);
        Oportunidad o;
        opciones.FallarSiempre = true;
        try
        {
            o = await plataforma.OportunidadAsync("T3", "0966600003", "Julia Caída Ficticia");
            // A3: sigue en el paso 13, con el lead asignado y sin CRM.
            (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
            await Plataforma.EsperarAsync(() => EstadoEntregaAsync(jefe, o.IdLead, "FALLIDO"), "no quedó pendiente");
            await jefe.AvisoAsync(o.IdLead.ToString(), "sigue pendiente en el CRM");
        }
        finally
        {
            opciones.FallarSiempre = false;
        }

        Registros(o).Should().Be(0);
        var sinCrm = await jefe.LeadAsync(o.IdLead, _ => true, "el jefe no ve el lead");
        sinCrm.Texto("lead", "idCrm").Should().BeNull();

        await jefe.HacerAsync(HttpMethod.Post, $"entregas/{o.IdLead}/reintento");
        await Plataforma.EsperarAsync(() => EstadoEntregaAsync(jefe, o.IdLead, "SINCRONIZADO"), "no se sincronizó");
        await jefe.HacerAsync(HttpMethod.Post, $"entregas/{o.IdLead}/reintento");
        await jefe.LeadAsync(o.IdLead, v => v.Texto("lead", "idCrm") is not null, "MS-05 no guardó el idCRM");

        (await EstadoEntregaAsync(jefe, o.IdLead, "SINCRONIZADO")).Should().BeTrue();
        Registros(o).Should().Be(1);
        plataforma
            .Broker.Count(e =>
                e.Clave == "ms11.lead-sincronizado" && e.Cuerpo.GetProperty("idLead").GetGuid() == o.IdLead
            )
            .Should()
            .Be(1);

        int Registros(Oportunidad de) => Crm.Registros.Values.Count(r => r.IdLead == de.IdLead);
    }

    [Fact]
    public async Task El_prospecto_cambia_la_cita_desde_el_chat_y_confirma_la_nueva()
    {
        var idAsesor = await plataforma.AsesorAsync("T4");
        var o = await plataforma.OportunidadAsync("T4", "0966600004", "Karla Cambio Ficticia");
        (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, idAsesor);
        await asesor.AceptarAsync(o);
        var idCita = await asesor.ProgramarRecordatorioAsync(o);
        await plataforma.AdelantarRecordatorioAsync(idCita);
        await o.Prospecto.EsperarAsync(Plataforma.Recordatorio);

        await o.Prospecto.DecirAsync("Cambiar la cita", "¿En qué agencia");
        await o.Prospecto.DecirAsync(o.NombreAgencia, "Estos son los horarios libres");
        var nueva = await o.Prospecto.DecirAsync(
            FlujoDosTests.Opcion(o.OtroHorario, o.NombreAgencia),
            "Tu cita quedó reprogramada"
        );
        nueva.Texto.Should().Contain("¿Confirmas tu asistencia?");
        (await CitaAsync(idCita)).Estado.Should().Be(EstadoCita.Reprogramada);
        await o.Prospecto.DecirAsync("Confirmo", "Tu asistencia quedó confirmada");

        var cita = await CitaAsync(idCita);
        cita.FechaHora.Should().Be(o.OtroHorario);
        cita.Estado.Should().Be(EstadoCita.Confirmada);
        using var agencia = plataforma.Colaborador(RolColaborador.Agencia, agencia: o.Agencia);
        await agencia.AvisoAsync("Cita confirmada", o.NombreAgencia);
        (await ConversacionAsync(o.IdConversacion)).Estado.Should().Be(EstadoConversacion.Derivada);
    }

    [Fact]
    public async Task Sin_respuesta_recordatorio_reactivacion_y_agotadas_sin_plantillas_de_mas()
    {
        var idAsesor = await plataforma.AsesorAsync("T5");
        var o = await plataforma.OportunidadAsync("T5", "0966600005", "Luis Silencio Ficticio");
        (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, idAsesor);
        await asesor.AceptarAsync(o);
        var idCita = await asesor.ProgramarRecordatorioAsync(o);

        await plataforma.AdelantarRecordatorioAsync(idCita);
        await o.Prospecto.EsperarAsync(Plataforma.Recordatorio);
        await plataforma.AdelantarRecordatorioAsync(idCita);
        await o.Prospecto.EsperarAsync(Plataforma.Reactivacion);
        await plataforma.AdelantarRecordatorioAsync(idCita);
        await asesor.AvisoAsync(o.IdLead.ToString(), "no respondió tras 1 reactivación");
        await asesor.LeadAsync(o.IdLead, v => v.Texto("lead", "prioridad") == "FRIO", "el lead no quedó frío");

        // Una vez agotadas, otra falta de respuesta ya no hace nada.
        await plataforma.AdelantarRecordatorioAsync(idCita);
        var sinRespuesta = await EventosDeCitaAsync(RecordatorioSinRespuesta.Clave, idCita, 3);
        await ProcesadoAsync<AsignacionDbContext>(
            plataforma.Asignacion,
            sinRespuesta[^1].Id,
            $"ms12-asignacion.{RecordatorioSinRespuesta.Clave}"
        );
        await using (var alcance = plataforma.Asignacion.Services.CreateAsyncScope())
        {
            var asignacion = await alcance
                .ServiceProvider.GetRequiredService<AsignacionDbContext>()
                .Asignaciones.SingleAsync(a => a.IdLead == o.IdLead, Cancelacion);
            asignacion.ReactivarEn.Should().BeNull();
            asignacion.Intentos.Should().Be(1);
        }

        Enviados(o, Plataforma.Recordatorio).Should().Be(1);
        Enviados(o, Plataforma.Reactivacion).Should().Be(1);
    }

    [Fact]
    public async Task Cierre_PERDIDO_no_divulga_el_motivo_ni_sigue_recordando_y_el_siguiente_mensaje_abre_otra()
    {
        const string Motivo = "Se fue a la entidad Zq7Wx";
        var idAsesor = await plataforma.AsesorAsync("T6");
        var o = await plataforma.OportunidadAsync("T6", "0966600006", "Mario Perdido Ficticio");
        (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, idAsesor);
        await asesor.AceptarAsync(o);
        var idCita = await asesor.ProgramarRecordatorioAsync(o);

        await asesor.HacerAsync(
            HttpMethod.Post,
            $"leads/{o.IdLead}/cierre",
            new { estado = "PERDIDO", motivo = Motivo }
        );
        await asesor.AvisoAsync(o.IdLead.ToString(), "el CRM está actualizado");
        await Plataforma.EsperarAsync(
            async () =>
                (await ConversacionAsync(o.IdConversacion)).Estado == EstadoConversacion.Cerrada
                && (await CitaAsync(idCita)).ProximoAvisoEn is null,
            "el cierre no llegó a la conversación y a la agenda"
        );

        // Aunque un recordatorio se cruzara con el cierre, MS-02 no lo envía.
        await plataforma.AdelantarRecordatorioAsync(idCita);
        var vencido = await EventosDeCitaAsync("ms10.recordatorio-vencido", idCita, 1);
        await ProcesadoAsync<ConversacionDbContext>(
            plataforma.Conversacion,
            vencido[0].Id,
            "ms02-conversacion.ms10.recordatorio-vencido"
        );
        Enviados(o, Plataforma.Recordatorio).Should().Be(0);

        await o.Prospecto.EscribirAsync("Hola otra vez");
        await Plataforma.EsperarAsync(
            async () => (await ConversacionesDeAsync(o.IdProspecto)).Count == 2,
            "no se abrió otra conversación"
        );
        (await ConversacionesDeAsync(o.IdProspecto))
            .Single(c => c.IdConversacion != o.IdConversacion)
            .Estado.Should()
            .NotBe(EstadoConversacion.Cerrada);

        using var jefe = plataforma.Colaborador(RolColaborador.JefeComercial);
        var vista = await jefe.LeadAsync(o.IdLead, _ => true, "el jefe no ve el lead");
        vista.Texto("lead", "motivoCierre").Should().Be(Motivo);
        string.Join('\n', plataforma.Broker.Select(e => e.Texto)).Should().NotContain("Zq7Wx");
        string.Join('\n', plataforma.Registros.Lineas).Should().NotContain("Zq7Wx");
        (await plataforma.VolcarEsquemaAsync("ms13")).Should().NotContain("Zq7Wx");
        (await plataforma.VolcarEsquemaAsync("ms14")).Should().NotContain("Zq7Wx");
    }

    [Fact]
    public async Task Los_datos_personales_no_quedan_en_claro_y_por_el_panel_solo_los_ve_el_asesor_asignado()
    {
        var idAsesor = await plataforma.AsesorAsync("T7");
        var o = await plataforma.OportunidadAsync("T7", "0966600007", "Nadia Reservada Zambrano");
        (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, idAsesor);
        await asesor.AceptarAsync(o);

        var propia = await asesor.LeadAsync(o.IdLead, v => v.Hay("ficha"), "no hay ficha");
        propia.Texto("ficha", "nombres").Should().Be(o.Datos.Nombre);
        propia.Texto("ficha", "cedula").Should().Be(o.Datos.Cedula);
        propia.Texto("ficha", "telefono").Should().Contain(o.Datos.Telefono[1..]);
        propia.Texto("ficha", "correo").Should().Be(o.Datos.Correo);
        // El historial llega enmascarado también a quien tiene el lead.
        propia.GetProperty("conversacion").ToString().Should().NotContain(o.Datos.Cedula);

        using var jefe = plataforma.Colaborador(RolColaborador.JefeComercial);
        var ajena = await jefe.LeadAsync(o.IdLead, v => v.Hay("ficha"), "el jefe no ve la ficha");
        ajena.Texto("ficha", "cedula").Should().Be("******" + o.Datos.Cedula[^4..]);
        ajena.Texto("ficha", "telefono").Should().Be("******" + o.Datos.Telefono[^4..]);
        foreach (var texto in (string[])[ajena.ToString(), (await jefe.LeerAsync("leads")).ToString()])
        {
            texto
                .Should()
                .NotContain(o.Datos.Cedula)
                .And.NotContain(o.Datos.Telefono[1..])
                .And.NotContain(o.Datos.Correo)
                .And.NotContain(o.Datos.Nombre);
        }

        using var otro = plataforma.Colaborador(RolColaborador.Asesor);
        using (
            var respuesta = await otro.GetAsync(new Uri($"/v1/panel/leads/{o.IdLead}", UriKind.Relative), Cancelacion)
        )
        {
            respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var idCita = await asesor.ProgramarRecordatorioAsync(o);
        await plataforma.AdelantarRecordatorioAsync(idCita);
        await o.Prospecto.EsperarAsync(Plataforma.Recordatorio);
        await o.Prospecto.DecirAsync("Confirmo", "Tu asistencia quedó confirmada");
        await plataforma.DesembolsarAsync(o, asesor);

        string[] claros = [o.Datos.Cedula, o.Datos.Telefono[1..], o.Datos.Correo];
        var oracle = await plataforma.VolcarOracleAsync();
        oracle.Should().Contain(o.Datos.Nombre, "el volcado debe incluir lo guardado");
        (string Donde, string Texto)[] volcados =
        [
            ("Oracle", oracle),
            ("Redis", await plataforma.VolcarRedisAsync()),
            ("el broker", string.Join('\n', plataforma.Broker.Select(e => e.Texto))),
            ("los registros", string.Join('\n', plataforma.Registros.Lineas)),
        ];
        foreach (var (donde, texto) in volcados)
        {
            foreach (var claro in claros)
            {
                texto.Should().NotContain(claro, "no puede quedar en claro en {0}", donde);
            }
        }

        // El nombre sí queda en el chat tal como se escribió (mensaje.contenido de MS-02, DAT-02); en nada más.
        foreach (var esquema in (string[])["ms04", "ms05", "ms10", "ms11", "ms12", "ms13", "ms14"])
        {
            (await plataforma.VolcarEsquemaAsync(esquema)).Should().NotContain(o.Datos.Nombre, esquema);
        }

        string.Join('\n', plataforma.Registros.Lineas).Should().NotContain(o.Datos.Nombre);
        plataforma
            .Broker.Where(e => e.Clave is not (MensajeRecibido.Clave or "ms01.enviar-mensaje"))
            .Should()
            .NotContain(e => e.Texto.Contains(o.Datos.Nombre, StringComparison.Ordinal));
    }

    [Fact]
    public async Task En_tiempo_real_el_asesor_recibe_lo_de_su_lead_y_otro_no()
    {
        var idAsesor = await plataforma.AsesorAsync("T8");
        await using var suyo = await EscucharAsync(idAsesor);
        await using var ajeno = await EscucharAsync(Guid.NewGuid());

        var o = await plataforma.OportunidadAsync("T8", "0966600008", "Óscar Tiempo Ficticio");
        (await plataforma.AsignadoAsync(o)).Should().Be(idAsesor);
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, idAsesor);
        await asesor.AceptarAsync(o);
        await suyo.HastaAsync(c => c.Tipo == "asesor-asignado" && c.IdLead == o.IdLead);
        await suyo.HastaAsync(c => c.Tipo == "asignacion-aceptada" && c.IdLead == o.IdLead);

        // Una conversación que pide asesor se avisa a todos: cuando al otro le llega, ya pasó lo anterior.
        await using var widget = await Widget.AbrirAsync(plataforma, "https://coop.july.prueba");
        await widget.DecirAsync("Hola", "Hola, soy July.");
        await widget.DecirAsync("Acepto", "¿En qué te ayudo?");
        await widget.DecirAsync("Quiero hablar con un asesor", "Avisé a un asesor");
        await ajeno.HastaAsync(c => c.Tipo == "conversacion-derivada");

        ajeno.Recibidos.Should().NotContain(c => c.IdLead == o.IdLead);
    }

    private CrmSimulado Crm => (CrmSimulado)plataforma.Entrega.Services.GetRequiredService<ICrmCooperativa>();

    private static async Task<bool> EstadoEntregaAsync(HttpClient jefe, Guid idLead, string estado) =>
        (await jefe.LeerAsync($"entregas?estado={estado}"))
            .EnumerateArray()
            .Any(e => e.GetProperty("idLead").GetGuid() == idLead);

    /// <summary>El inbox del consumidor es la señal de que ya decidió qué hacer con ese evento.</summary>
    private static async Task ProcesadoAsync<TContexto>(
        Microsoft.AspNetCore.Builder.WebApplication servicio,
        Guid idEvento,
        string consumidor
    )
        where TContexto : DbContext =>
        await Plataforma.EsperarAsync(
            async () =>
            {
                await using var alcance = servicio.Services.CreateAsyncScope();
                return await alcance
                    .ServiceProvider.GetRequiredService<TContexto>()
                    .Set<InboxMessage>()
                    .AnyAsync(m => m.EventoId == idEvento && m.Consumidor == consumidor, Cancelacion);
            },
            $"{consumidor} no procesó el evento"
        );

    private async Task<Conversacion> ConversacionAsync(Guid id)
    {
        await using var alcance = plataforma.Conversacion.Services.CreateAsyncScope();
        return await alcance
            .ServiceProvider.GetRequiredService<ConversacionDbContext>()
            .Conversaciones.SingleAsync(c => c.IdConversacion == id, Cancelacion);
    }

    /// <summary>Las plantillas que July le mandó a ese teléfono.</summary>
    private int Enviados(Oportunidad o, string texto) =>
        plataforma
            .Broker.Where(e =>
                e.Clave == "ms01.enviar-mensaje"
                && e.Cuerpo.GetProperty("contenido").GetString()!.Contains(texto, StringComparison.Ordinal)
                && e.Cuerpo.GetProperty("telefonoCifrado").GetString() is { } cifrado
                && plataforma.Cifrador.Descifrar(Convert.FromBase64String(cifrado)) == o.Datos.Telefono
            )
            .Count();

    private async Task<IReadOnlyList<EnElBroker>> EventosDeCitaAsync(string clave, Guid idCita, int cuantos)
    {
        List<EnElBroker> Buscar() =>
            [.. plataforma.Broker.Where(e => e.Clave == clave && e.Cuerpo.GetProperty("idCita").GetGuid() == idCita)];
        await Plataforma.EsperarAsync(() => Buscar().Count >= cuantos, $"faltan eventos {clave}");
        return Buscar();
    }

    private async Task<List<Conversacion>> ConversacionesDeAsync(Guid idProspecto)
    {
        await using var alcance = plataforma.Conversacion.Services.CreateAsyncScope();
        return await alcance
            .ServiceProvider.GetRequiredService<ConversacionDbContext>()
            .Conversaciones.Where(c => c.IdProspecto == idProspecto)
            .ToListAsync(Cancelacion);
    }

    private async Task<Cita> CitaAsync(Guid id)
    {
        await using var alcance = plataforma.Agenda.Services.CreateAsyncScope();
        return await alcance
            .ServiceProvider.GetRequiredService<AgendaDbContext>()
            .Citas.SingleAsync(c => c.IdCita == id, Cancelacion);
    }

    private async Task<Escucha> EscucharAsync(Guid idAsesor)
    {
        var token = TokensPrueba.ParaAudiencias(RolColaborador.Asesor, ["bff-panel"], idAsesor.ToString());
        var escucha = new Escucha(
            new HubConnectionBuilder()
                .WithUrl(
                    new Uri($"{Plataforma.Url(plataforma.Panel)}{PanelExtensions.RutaTiempoReal}?access_token={token}"),
                    o =>
                    {
                        o.Transports = HttpTransportType.WebSockets;
                        o.SkipNegotiation = true;
                    }
                )
                .Build()
        );
        await escucha.IniciarAsync(Cancelacion);
        return escucha;
    }

    /// <summary>Un panel abierto: guarda lo que le llega.</summary>
    private sealed class Escucha : IAsyncDisposable
    {
        private readonly HubConnection _conexion;
        private readonly Channel<Cambio> _buzon = Channel.CreateUnbounded<Cambio>();

        public Escucha(HubConnection conexion)
        {
            _conexion = conexion;
            conexion.On<Cambio>(Reparto.Metodo, c => _buzon.Writer.TryWrite(c));
        }

        public List<Cambio> Recibidos { get; } = [];

        public Task IniciarAsync(CancellationToken cancelacion) => _conexion.StartAsync(cancelacion);

        public async Task HastaAsync(Func<Cambio, bool> esperado)
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
            limite.CancelAfter(TimeSpan.FromSeconds(60));
            while (!Recibidos.Any(esperado))
            {
                Recibidos.Add(await _buzon.Reader.ReadAsync(limite.Token));
            }
        }

        public ValueTask DisposeAsync() => _conexion.DisposeAsync();
    }
}
