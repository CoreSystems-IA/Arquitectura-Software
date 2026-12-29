using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Leads;
using July.Services.Shared.Seguridad;
using July.Services.Shared.Solicitudes;
using Microsoft.AspNetCore.SignalR;

namespace July.Panel.Bff.Features.TiempoReal;

/// <summary>Lo que recibe el panel: qué cambió y sus identificadores, sin datos personales.</summary>
public sealed record Cambio(
    string Tipo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? IdLead,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? Id
);

/// <summary>Traduce cada evento a un <see cref="Cambio"/> y elige a qué grupos va.</summary>
public sealed class Reparto(IHubContext<PanelHub> hub)
{
    public const string Metodo = "cambio";

    public static readonly IReadOnlyCollection<string> Claves =
    [
        EnviarAviso,
        ConversacionDerivada,
        LeadRegistrado,
        CitaReservada,
        CitaReprogramada,
        CitaConfirmada,
        CitaAtendida.Clave,
        AsesorAsignado.Clave,
        AsignacionAceptada.Clave,
        PlazoAtencionVencido.Clave,
        ReactivacionesAgotadas.Clave,
        PrioridadCalculada.Clave,
        LeadSincronizado.Clave,
        SincronizacionFallida.Clave,
        LeadCerrado.Clave,
        SolicitudEnResolucion.Clave,
        SolicitudResuelta.Clave,
    ];

    private const string EnviarAviso = "ms13.enviar-aviso";
    private const string ConversacionDerivada = "ms02.conversacion-derivada";
    private const string LeadRegistrado = "ms05.lead-registrado";
    private const string CitaReservada = "ms10.cita-reservada";
    private const string CitaReprogramada = "ms10.cita-reprogramada";
    private const string CitaConfirmada = "ms10.cita-confirmada";

    // shortcut: el asesor de cada lead se aprende de los eventos y vive en memoria; tras reiniciar la réplica, un
    // evento sin asesor no le llega hasta que haya otra asignación. Con lectura a MS-05 o caché compartida si hace falta.
    private readonly ConcurrentDictionary<Guid, Guid> _asesores = new();

    // Las conexiones de esta réplica y sus grupos. SignalR envía grupo por grupo: con dos grupos llegaría dos veces.
    private readonly ConcurrentDictionary<string, IReadOnlyCollection<string>> _conexiones = new();

    public void Conectar(string conexion, IReadOnlyCollection<string> grupos) => _conexiones[conexion] = grupos;

    public void Desconectar(string conexion) => _conexiones.TryRemove(conexion, out _);

    public Task RepartirAsync(string clave, ReadOnlyMemory<byte> cuerpo, CancellationToken cancelacion)
    {
        if (JsonNode.Parse(cuerpo.Span) is not JsonObject evento)
        {
            return Task.CompletedTask;
        }

        var idLead = Id(evento, "idLead");
        List<string> grupos = [];
        Guid? id = null;
        switch (clave)
        {
            case EnviarAviso:
                // El identificador del aviso es el del comando.
                id = Id(evento, "id");
                Destinatario(evento, grupos);
                break;
            case ConversacionDerivada:
                // Todavía no es de nadie: la puede tomar cualquier asesor.
                id = Id(evento, "idConversacion");
                grupos.Add(Grupos.Rol(RolesPanel.Asesor));
                break;
            case CitaReservada or CitaReprogramada or CitaConfirmada or CitaAtendida.Clave:
                id = Id(evento, "idCita");
                if ((string?)evento["agencia"] is { } agencia)
                {
                    grupos.Add(Grupos.Agencia(agencia));
                }

                AsesorDe(idLead, grupos);
                break;
            case SolicitudEnResolucion.Clave:
                id = Id(evento, "idSolicitud");
                grupos.Add(Grupos.Rol(RolesPanel.ComiteCredito));
                Colaborador(Id(evento, "idColaborador"), grupos);
                break;
            case SolicitudResuelta.Clave:
                id = Id(evento, "idSolicitud");
                grupos.Add(Grupos.Rol(RolesPanel.ComiteCredito));
                AsesorDe(idLead, grupos);
                break;
            default:
                grupos.Add(Grupos.Rol(RolesPanel.JefeComercial));
                if (Id(evento, "idAsesor") is { } asesor)
                {
                    Colaborador(asesor, grupos);
                    if (idLead is { } lead && (clave == AsesorAsignado.Clave || clave == AsignacionAceptada.Clave))
                    {
                        _asesores[lead] = asesor;
                    }
                }
                else
                {
                    AsesorDe(idLead, grupos);
                }

                if (idLead is { } cerrado && clave == LeadCerrado.Clave)
                {
                    _asesores.TryRemove(cerrado, out _);
                }

                break;
        }

        string[] destinos = [.. _conexiones.Where(c => c.Value.Any(grupos.Contains)).Select(c => c.Key)];
        return destinos.Length == 0
            ? Task.CompletedTask
            : hub
                .Clients.Clients(destinos)
                .SendAsync(Metodo, new Cambio(clave[(clave.IndexOf('.') + 1)..], idLead, id), cancelacion);
    }

    private static void Destinatario(JsonObject aviso, List<string> grupos)
    {
        Colaborador(Id(aviso, "idColaboradorDestino"), grupos);
        var rol = (string?)aviso["rolDestino"];
        if (rol == RolesPanel.Agencia && (string?)aviso["agencia"] is { } agencia)
        {
            grupos.Add(Grupos.Agencia(agencia));
        }
        else if (rol is not null)
        {
            grupos.Add(Grupos.Rol(rol));
        }
    }

    private static Guid? Id(JsonObject evento, string campo) =>
        evento[campo] is JsonValue v && v.TryGetValue<Guid>(out var id) ? id : null;

    private static void Colaborador(Guid? id, List<string> grupos)
    {
        if (id is { } valor)
        {
            grupos.Add(Grupos.Colaborador(valor));
        }
    }

    private void AsesorDe(Guid? idLead, List<string> grupos)
    {
        if (idLead is { } lead && _asesores.TryGetValue(lead, out var asesor))
        {
            grupos.Add(Grupos.Colaborador(asesor));
        }
    }
}
