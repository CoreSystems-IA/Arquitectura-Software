using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using July.Services.Agenda.Models;
using July.Services.Agenda.Shared.Data;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Leads.Shared.Data;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace July.Flujos.Tests;

/// <summary>Un lead precalificado como APTO y con cita, listo para el flujo 3.</summary>
internal sealed record Oportunidad(
    Whatsapp Prospecto,
    FlujoDosTests.Persona Datos,
    Guid IdLead,
    Guid IdConversacion,
    Guid IdProspecto,
    string Agencia,
    DateTimeOffset Cita,
    DateTimeOffset OtroHorario
)
{
    public string NombreAgencia => $"Agencia {Agencia}";
}

/// <summary>Lo que se repite para llegar a cada punto del flujo 3, por los canales y por el panel.</summary>
internal static class Oportunidades
{
    private static readonly string[] Lineas = ["CONSUMO"];

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public static async Task<JsonElement> LeerAsync(this HttpClient cliente, string ruta) =>
        await cliente.GetFromJsonAsync<JsonElement>(new Uri($"/v1/panel/{ruta}", UriKind.Relative), Cancelacion);

    /// <summary>La acción tiene que salir bien; si no, el problema que contestó el servicio queda a la vista.</summary>
    public static async Task HacerAsync(this HttpClient cliente, HttpMethod metodo, string ruta, object? cuerpo = null)
    {
        using var peticion = new HttpRequestMessage(metodo, new Uri($"/v1/panel/{ruta}", UriKind.Relative))
        {
            Content = cuerpo is null ? null : JsonContent.Create(cuerpo),
        };
        using var respuesta = await cliente.SendAsync(peticion, Cancelacion);
        respuesta
            .IsSuccessStatusCode.Should()
            .BeTrue("{0} {1}: {2}", metodo, ruta, await respuesta.Content.ReadAsStringAsync(Cancelacion));
    }

    /// <summary>El Administrador lo registra y él mismo marca que puede recibir leads.</summary>
    public static async Task<Guid> AsesorAsync(this Plataforma plataforma, string agencia)
    {
        var id = Guid.NewGuid();
        using var administrador = plataforma.Colaborador(RolColaborador.Administrador);
        await administrador.HacerAsync(
            HttpMethod.Put,
            $"colaboradores/{id}",
            new
            {
                nombre = "Asesora Ficticia",
                rol = ValorCls.De(RolColaborador.Asesor),
                agencia,
                correo = $"{id:N}@coop.july.prueba",
                lineas = Lineas,
            }
        );
        using var asesor = plataforma.Colaborador(RolColaborador.Asesor, id);
        await asesor.HacerAsync(HttpMethod.Put, "asesores/yo/disponibilidad", new { disponible = true });
        return id;
    }

    /// <summary>Flujos 1 y 2 por WhatsApp hasta la cita reservada en una agencia propia.</summary>
    public static async Task<Oportunidad> OportunidadAsync(
        this Plataforma plataforma,
        string agencia,
        string telefono,
        string nombre
    )
    {
        var datos = FlujoDosTests.Persona.Nueva(nombre, $"{agencia.ToLowerInvariant()}@correo.prueba") with
        {
            Telefono = telefono,
        };
        return await plataforma.OportunidadAsync(new Whatsapp(plataforma, telefono), agencia, datos, saludar: true);
    }

    public static async Task<Oportunidad> OportunidadAsync(
        this Plataforma plataforma,
        Whatsapp prospecto,
        string agencia,
        FlujoDosTests.Persona datos,
        bool saludar,
        string? numero = null
    )
    {
        var (cita, otro) = (FlujoDosTests.Manana(5, 9), FlujoDosTests.Manana(5, 11));
        var nombreAgencia = $"Agencia {agencia}";
        await plataforma.PublicarAgenciaAsync(agencia, nombreAgencia, cita, otro);
        if (saludar)
        {
            numero = await FlujoDosTests.HastaElLeadAsync(prospecto);
        }

        await FlujoDosTests.HastaConfirmadaAsync(prospecto, datos, "1400", telefonoAparte: false);
        await prospecto.DecirAsync("Simular mi crédito", "Tu cuota mensual sería de");
        await prospecto.DecirAsync("Seguir con esta simulación", "Elegiste");
        await prospecto.DecirAsync("Precalificar", "Resultado preliminar y no vinculante: apto.");
        await prospecto.DecirAsync("Agendar una cita", "¿En qué agencia");
        await prospecto.DecirAsync(nombreAgencia, "Estos son los horarios libres");
        await prospecto.DecirAsync(FlujoDosTests.Opcion(cita, nombreAgencia), "Tu cita quedó reservada");

        await using var conversaciones = plataforma.Conversacion.Services.CreateAsyncScope();
        var c = await conversaciones
            .ServiceProvider.GetRequiredService<ConversacionDbContext>()
            .Conversaciones.AsNoTracking()
            .SingleAsync(x => x.NumeroSeguimiento == numero, Cancelacion);
        await using var leads = plataforma.Leads.Services.CreateAsyncScope();
        var lead = await leads
            .ServiceProvider.GetRequiredService<LeadsDbContext>()
            .Leads.AsNoTracking()
            .SingleAsync(l => l.IdConversacion == c.IdConversacion, Cancelacion);
        return new(prospecto, datos, lead.IdLead, c.IdConversacion, c.IdProspecto, agencia, cita, otro);
    }

    /// <summary>Espera el aviso en la bandeja del panel de ese colaborador.</summary>
    public static Task AvisoAsync(this HttpClient cliente, params string[] partes) =>
        Plataforma.EsperarAsync(
            async () => (await cliente.LeerAsync("avisos")).EnumerateArray().Any(a => Contiene(a, partes)),
            $"falta el aviso «{string.Join(" … ", partes)}»"
        );

    /// <summary>El detalle del lead tal como se lo da el panel a ese colaborador, cuando cumple la condición.</summary>
    public static async Task<JsonElement> LeadAsync(
        this HttpClient cliente,
        Guid idLead,
        Func<JsonElement, bool> cumple,
        string queFalta
    )
    {
        var vista = default(JsonElement);
        await Plataforma.EsperarAsync(
            async () =>
            {
                using var respuesta = await cliente.GetAsync(
                    new Uri($"/v1/panel/leads/{idLead}", UriKind.Relative),
                    Cancelacion
                );
                if (!respuesta.IsSuccessStatusCode)
                {
                    return false;
                }

                vista = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
                return cumple(vista);
            },
            queFalta
        );
        return vista;
    }

    public static bool Hay(this JsonElement vista, string parte) =>
        vista.TryGetProperty(parte, out var valor)
        && valor.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);

    public static string? Texto(this JsonElement vista, string parte, string campo) =>
        vista.Hay(parte) && vista.GetProperty(parte).Hay(campo)
            ? vista.GetProperty(parte).GetProperty(campo).GetString()
            : null;

    /// <summary>Con la ficha entregada con su cita y el lead asignado; devuelve a quién.</summary>
    public static async Task<Guid> AsignadoAsync(this Plataforma plataforma, Oportunidad o, params Guid[] menos)
    {
        using var jefe = plataforma.Colaborador(RolColaborador.JefeComercial);
        var vista = await jefe.LeadAsync(
            o.IdLead,
            v =>
                v.Texto("asignacion", "estado") == "ASIGNADO"
                && v.Texto("ficha", "idCita") is not null
                && !menos.Contains(Guid.Parse(v.Texto("asignacion", "idAsesor")!)),
            $"el lead {o.IdLead} no se asignó"
        );
        return Guid.Parse(vista.Texto("asignacion", "idAsesor")!);
    }

    /// <summary>El asesor acepta por el panel y el prospecto se entera (pasos 18 a 23).</summary>
    public static async Task AceptarAsync(this HttpClient asesor, Oportunidad o)
    {
        await asesor.HacerAsync(HttpMethod.Post, $"asignaciones/{o.IdLead}/aceptacion");
        await o.Prospecto.EsperarAsync("te atiende un asesor comercial");
        await asesor.LeadAsync(o.IdLead, v => v.Texto("lead", "estado") == "EN_GESTION", "el lead no pasó a gestión");
    }

    /// <summary>Paso 25. Devuelve la cita.</summary>
    public static async Task<Guid> ProgramarRecordatorioAsync(this HttpClient asesor, Oportunidad o)
    {
        var vista = await asesor.LeadAsync(
            o.IdLead,
            v => v.Hay("citas") && v.GetProperty("citas").GetArrayLength() == 1,
            "el asesor no ve la cita"
        );
        var idCita = vista.GetProperty("citas")[0].GetProperty("idCita").GetGuid();
        await asesor.HacerAsync(
            HttpMethod.Put,
            $"citas/{idCita}/recordatorio",
            new { fecha = DateTimeOffset.UtcNow.AddHours(1).ToString("O") }
        );
        return idCita;
    }

    /// <summary>Lo que el trabajo de MS-10 tenía que hacer más tarde, le toca ya.</summary>
    public static async Task AdelantarRecordatorioAsync(this Plataforma plataforma, Guid idCita)
    {
        await using var alcance = plataforma.Agenda.Services.CreateAsyncScope();
        var antes = DateTimeOffset.UtcNow.AddSeconds(-1);
        (
            await alcance
                .ServiceProvider.GetRequiredService<AgendaDbContext>()
                .Citas.Where(c => c.IdCita == idCita)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.ProximoAvisoEn, antes), Cancelacion)
        )
            .Should()
            .Be(1);
    }

    /// <summary>
    /// La atención solo se registra desde la hora de la cita: se mueve a ahora, con el horario que ella exige.
    /// </summary>
    public static async Task LlegarHoraDeLaCitaAsync(this Plataforma plataforma, Guid idCita)
    {
        await using var alcance = plataforma.Agenda.Services.CreateAsyncScope();
        var agenda = alcance.ServiceProvider.GetRequiredService<AgendaDbContext>();
        var agencia = await agenda.Citas.Where(c => c.IdCita == idCita).Select(c => c.Agencia).SingleAsync(Cancelacion);
        var ahora = DateTimeOffset.UtcNow.AddSeconds(-1);
        agenda.Horarios.Add(new HorarioAgencia(agencia, ahora, Guid.NewGuid(), ahora));
        await agenda.SaveChangesAsync(Cancelacion);
        (
            await agenda
                .Citas.Where(c => c.IdCita == idCita)
                .ExecuteUpdateAsync(
                    // El recordatorio es anterior a la cita: retrocede con ella.
                    u =>
                        u.SetProperty(c => c.FechaHora, ahora)
                            .SetProperty(c => c.FechaRecordatorio, (DateTimeOffset?)ahora.AddHours(-1)),
                    Cancelacion
                )
        )
            .Should()
            .Be(1);
    }

    /// <summary>Pasos 40 a 55: documentos, resolución del Comité y cierre como DESEMBOLSADO.</summary>
    public static async Task DesembolsarAsync(this Plataforma plataforma, Oportunidad o, HttpClient asesor)
    {
        var solicitudes = await asesor.LeerAsync($"solicitudes?lead={o.IdLead}");
        var idSolicitud = solicitudes[0].GetProperty("idSolicitud").GetGuid();
        await asesor.HacerAsync(HttpMethod.Post, $"solicitudes/{idSolicitud}/documentos", new { documento = "Cédula" });
        await asesor.HacerAsync(HttpMethod.Post, $"solicitudes/{idSolicitud}/resolucion/envio");
        using var comite = plataforma.Colaborador(RolColaborador.ComiteCredito);
        await comite.AvisoAsync(o.IdLead.ToString(), "espera resolución");
        var leida = await comite.LeerAsync($"solicitudes/{idSolicitud}");
        leida.GetProperty("estado").GetString().Should().Be("EN_RESOLUCION");
        leida.GetProperty("documentos").EnumerateArray().Select(d => d.GetString()).Should().Equal("Cédula");
        var cierre = new Uri($"/v1/panel/leads/{o.IdLead}/cierre", UriKind.Relative);
        var desembolso = new { estado = "DESEMBOLSADO" };
        using (var antes = await asesor.PostAsJsonAsync(cierre, desembolso, Cancelacion))
        {
            antes.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await antes.Content.ReadAsStringAsync(Cancelacion)).Should().Contain("MS05.SOLICITUD_NO_APROBADA");
        }

        await comite.HacerAsync(HttpMethod.Post, $"solicitudes/{idSolicitud}/resolucion", new { estado = "APROBADA" });
        await asesor.AvisoAsync(o.IdLead.ToString(), "APROBADA");
        // La aprobación llega a MS-05 por evento: hasta entonces el cierre sigue dando 409.
        await Plataforma.EsperarAsync(
            async () =>
            {
                using var respuesta = await asesor.PostAsJsonAsync(cierre, desembolso, Cancelacion);
                return respuesta.IsSuccessStatusCode;
            },
            "el lead no admitió el cierre como DESEMBOLSADO"
        );
        // Paso 55: llega cuando el CRM ya tiene el estado final.
        await asesor.AvisoAsync(o.IdLead.ToString(), "el CRM está actualizado");
    }

    private static bool Contiene(JsonElement aviso, string[] partes)
    {
        var contenido = aviso.GetProperty("contenido").GetString()!;
        return partes.All(p => contenido.Contains(p, StringComparison.Ordinal));
    }
}
