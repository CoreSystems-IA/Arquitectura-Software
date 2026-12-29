using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Panel.Bff.Features.TiempoReal;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Solicitudes;
using Microsoft.AspNetCore.SignalR;
using PactNet;
using PactNet.Matchers;

namespace July.Contrato.Tests;

/// <summary>
/// El BFF como consumidor de eventos: el <c>Reparto</c> real lee por nombre solo estos campos, así que un cambio de
/// nombre no lo ve el compilador. El proveedor es el record con el que publica el servicio.
/// </summary>
public sealed class ContratosPanelEventosTests
{
    private const string Panel = "bff-panel";
    private const string AvisoAColaborador = "aviso-a-colaborador";

    private static readonly Guid Lead = new("11111111-0000-0000-0000-000000000001");
    private static readonly Guid Asesor = new("11111111-0000-0000-0000-000000000002");
    private static readonly Guid Otro = new("11111111-0000-0000-0000-000000000003");
    private static readonly Guid Recurso = new("11111111-0000-0000-0000-000000000004");
    private static readonly DateTimeOffset Cuando = DateTimeOffset.UtcNow;

    private static readonly string Jefe = Grupos.Rol("JEFE_COMERCIAL");
    private static readonly string Comite = Grupos.Rol("COMITE_CREDITO");
    private static readonly string Asesores = Grupos.Rol("ASESOR");
    private static readonly string DelAsesor = Grupos.Colaborador(Asesor);
    private static readonly string Loja = Grupos.Agencia("LOJA");

    public static TheoryData<string> Casos => [.. Reparto.Claves, AvisoAColaborador];

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task El_publicador_cumple_lo_que_lee_el_reparto(string caso)
    {
        var (proveedor, evento, campos, grupos, id) = Caso(caso);
        var forma = campos.ToDictionary(c => c.Key, c => Match.Type(c.Value));
        var config = Pactos.Configuracion();

        await Pact.V4(Panel, proveedor, config)
            .WithMessageInteractions()
            .ExpectsToReceive(caso)
            .WithJsonContent(forma)
            .VerifyAsync<JsonElement>(async cable =>
            {
                var hub = new HubAnotado();
                var reparto = new Reparto(hub);
                foreach (var grupo in (string[])[Jefe, Comite, Asesores, DelAsesor, Loja])
                {
                    reparto.Conectar(grupo, [grupo]);
                }

                await reparto.RepartirAsync(
                    evento.ClaveEnrutamiento,
                    JsonSerializer.SerializeToUtf8Bytes(cable),
                    TestContext.Current.CancellationToken
                );

                hub.Destinos.Should().BeEquivalentTo(grupos);
                Guid? lead = campos.ContainsKey("idLead") ? Lead : null;
                hub.Cambio.Should().Be(new Cambio(evento.ClaveEnrutamiento.Split('.')[1], lead, id));
            });

        ContratosMensajeTests.Verificar(Pactos.Archivo(config, Panel, proveedor), proveedor, (caso, evento));
    }

    /// <summary>Publicador, evento, campos que lee el reparto (con su ejemplo), a quién le llega y con qué id.</summary>
    private static (
        string Proveedor,
        IntegrationEvent Evento,
        Dictionary<string, object> Campos,
        string[] Grupos,
        Guid? Id
    ) Caso(string caso)
    {
        const string Ms05 = "ms05-leads";
        const string Ms10 = "ms10-agenda";
        const string Ms12 = "ms12-asignacion";

        static Dictionary<string, object> Campos(params (string Nombre, object Valor)[] campos) =>
            campos.ToDictionary(c => c.Nombre, c => c.Valor);

        var soloLead = Campos(("idLead", Lead));
        var leadYAsesor = Campos(("idLead", Lead), ("idAsesor", Asesor));
        var cita = Campos(("idCita", Recurso), ("idLead", Lead), ("agencia", "LOJA"));
        string[] alJefeYSuAsesor = [Jefe, DelAsesor];

        return caso switch
        {
            "ms13.enviar-aviso" => (
                Ms10,
                new EnviarAviso
                {
                    Id = Recurso,
                    RolDestino = RolColaborador.Agencia,
                    Agencia = "LOJA",
                    Contenido = "x",
                },
                Campos(("id", Recurso), ("rolDestino", "AGENCIA"), ("agencia", "LOJA")),
                [Loja],
                Recurso
            ),
            AvisoAColaborador => (
                Ms12,
                new EnviarAviso
                {
                    Id = Recurso,
                    IdColaboradorDestino = Asesor,
                    Contenido = "x",
                },
                Campos(("id", Recurso), ("idColaboradorDestino", Asesor)),
                [DelAsesor],
                Recurso
            ),
            "ms02.conversacion-derivada" => (
                "ms02-conversacion",
                new ConversacionDerivada(Recurso, Otro, TipoCanal.Web),
                Campos(("idConversacion", Recurso)),
                [Asesores],
                Recurso
            ),
            "ms05.lead-registrado" => (
                Ms05,
                new LeadRegistrado(Lead, Otro, Otro, "MICRO", EstadoLead.Precalificado),
                soloLead,
                [Jefe],
                null
            ),
            "ms10.cita-reservada" => (Ms10, new CitaReservada(Recurso, Lead, "LOJA", Cuando), cita, [Loja], Recurso),
            "ms10.cita-reprogramada" => (
                Ms10,
                new CitaReprogramada(Recurso, Lead, "LOJA", Cuando),
                cita,
                [Loja],
                Recurso
            ),
            "ms10.cita-confirmada" => (Ms10, new CitaConfirmada(Recurso, Lead, "LOJA", Cuando), cita, [Loja], Recurso),
            CitaAtendida.Clave => (Ms10, new CitaAtendida(Recurso, Lead, "LOJA", Cuando, Otro), cita, [Loja], Recurso),
            AsesorAsignado.Clave => (
                Ms12,
                new AsesorAsignado(Lead, Asesor, Otro, Cuando, Cuando),
                leadYAsesor,
                alJefeYSuAsesor,
                null
            ),
            AsignacionAceptada.Clave => (
                Ms12,
                new AsignacionAceptada(Lead, Otro, Asesor),
                leadYAsesor,
                alJefeYSuAsesor,
                null
            ),
            PlazoAtencionVencido.Clave => (
                Ms12,
                new PlazoAtencionVencido(Lead, Asesor, Cuando),
                leadYAsesor,
                alJefeYSuAsesor,
                null
            ),
            ReactivacionesAgotadas.Clave => (
                Ms12,
                new ReactivacionesAgotadas(Lead, Asesor),
                leadYAsesor,
                alJefeYSuAsesor,
                null
            ),
            PrioridadCalculada.Clave => (
                "ms11-entrega",
                new PrioridadCalculada(Lead, Prioridad.Caliente, Otro),
                soloLead,
                [Jefe],
                null
            ),
            LeadSincronizado.Clave => (
                "ms11-entrega",
                new LeadSincronizado(Lead, Otro, Otro, "MICRO", EstadoLead.Precalificado),
                soloLead,
                [Jefe],
                null
            ),
            SincronizacionFallida.Clave => (
                "ms11-entrega",
                new SincronizacionFallida(Lead, Otro, Otro, "MICRO", EstadoLead.Precalificado),
                soloLead,
                [Jefe],
                null
            ),
            LeadCerrado.Clave => (
                Ms05,
                new LeadCerrado(Lead, Otro, Otro, Asesor, EstadoLead.Perdido),
                leadYAsesor,
                alJefeYSuAsesor,
                null
            ),
            SolicitudEnResolucion.Clave => (
                "ms06-solicitud",
                new SolicitudEnResolucion(Recurso, Lead, Asesor),
                Campos(("idSolicitud", Recurso), ("idLead", Lead), ("idColaborador", Asesor)),
                [Comite, DelAsesor],
                Recurso
            ),
            SolicitudResuelta.Clave => (
                "ms06-solicitud",
                new SolicitudResuelta(Recurso, Lead, EstadoSolicitud.Aprobada, Otro),
                Campos(("idSolicitud", Recurso), ("idLead", Lead)),
                [Comite],
                Recurso
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(caso), caso, "Sin pacto"),
        };
    }

    /// <summary>Anota a quién y qué enviaría SignalR.</summary>
    private sealed class HubAnotado : IHubContext<PanelHub>, IHubClients, IClientProxy
    {
        public IReadOnlyList<string> Destinos { get; private set; } = [];

        public Cambio? Cambio { get; private set; }

        IHubClients IHubContext<PanelHub>.Clients => this;

        IGroupManager IHubContext<PanelHub>.Groups => throw new NotSupportedException();

        public IClientProxy All => throw new NotSupportedException();

        public IClientProxy Clients(IReadOnlyList<string> connectionIds)
        {
            Destinos = connectionIds;
            return this;
        }

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            Cambio = (Cambio?)args[0];
            return Task.CompletedTask;
        }

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

        public IClientProxy Client(string connectionId) => throw new NotSupportedException();

        public IClientProxy Group(string groupName) => throw new NotSupportedException();

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();

        public IClientProxy User(string userId) => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
    }
}
