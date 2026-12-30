using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Agenda.Features.RegistrarAtencion.V1;
using July.Services.Asignacion.Features;
using July.Services.Auditoria.Features.RegistrarEvento.V1;
using July.Services.Conversaciones.Features.CerrarConversacion.V1;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Solicitudes;
using July.Services.Solicitudes.Features.RegistrarAsesor.V1;
using July.Services.Solicitudes.Features.ResolverSolicitud.V1;
using Microsoft.Extensions.Options;
using PactNet;
using PactNet.Matchers;
using Agenda = July.Services.Agenda.TestShared;
using Asignaciones = July.Services.Asignacion.TestShared;
using Conversaciones = July.Services.Conversaciones.TestShared;
using Entrega = July.Services.Entrega.TestShared;
using Leads = July.Services.Leads.TestShared;
using Solicitudes = July.Services.Solicitudes.TestShared;

namespace July.Contrato.Tests;

/// <summary>SCRUM-46: los eventos de la atención, la resolución y el cierre, publicados por su manejador real.</summary>
public sealed class ContratosCierreTests
{
    private static readonly object Id = Match.Type(Guid.Empty.ToString());
    private static readonly object Cuando = Match.Type("2026-12-24T15:00:00+00:00");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("ms02-conversacion")]
    [InlineData("ms10-agenda")]
    [InlineData("ms11-entrega")]
    [InlineData("ms12-asignacion")]
    [InlineData("ms14-auditoria")]
    public async Task MS05_publica_LeadCerrado_como_lo_esperan(string consumidor)
    {
        var publicador = new Leads.PublicadorEnMemoria();
        var repositorio = new Leads.RepositorioEnMemoria(publicador);
        var lead = Leads.Datos.EnEstado(EstadoLead.EnGestion);
        var asesor = Guid.NewGuid();
        typeof(July.Services.Leads.Models.Lead)
            .GetProperty(nameof(July.Services.Leads.Models.Lead.IdAsesor))!
            .SetValue(lead, asesor);
        repositorio.Leads.Add(lead);
        await new July.Services.Leads.Features.CerrarLead.V1.CerrarLeadManejador(
            repositorio,
            publicador,
            TimeProvider.System
        ).HandleAsync(new(lead.IdLead, asesor, EstadoLead.Perdido, "Sin ingresos"), Cancelacion);

        await CumplirAsync<LeadCerrado>(
            consumidor,
            "ms05-leads",
            publicador.Eventos.OfType<July.Services.Shared.Leads.LeadCerrado>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idConversacion = Id,
                idProspecto = Id,
                idAsesor = Id,
                estado = Match.Regex("PERDIDO", "^(DESEMBOLSADO|PERDIDO)$"),
            },
            consumidor switch
            {
                "ms02-conversacion" => CierraLaConversacionAsync,
                "ms10-agenda" => CierraLasCitasAsync,
                "ms11-entrega" => CierraLaFichaAsync,
                "ms12-asignacion" => async e => await RecibirEnAsignacionAsync(e),
                _ => Traducir,
            }
        );
    }

    [Theory]
    [InlineData("ms12-asignacion")]
    [InlineData("ms14-auditoria")]
    public async Task MS10_publica_CitaAtendida_como_la_esperan(string consumidor)
    {
        var agenda = new Agenda.AgendaEnMemoria();
        var cita = July.Services.Agenda.Models.Cita.Reservar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Agenda.Datos.Agencia,
            Agenda.Datos.Ahora,
            Agenda.Datos.Ahora
        );
        agenda.Citas.Add(cita.IdCita, cita);
        await new RegistrarAtencionManejador(agenda, agenda, new Agenda.RelojFijo(Agenda.Datos.Ahora)).HandleAsync(
            new(cita.IdCita, Agenda.Datos.Agencia, Guid.NewGuid()),
            Cancelacion
        );

        await CumplirAsync<CitaAtendida>(
            consumidor,
            "ms10-agenda",
            agenda.Eventos.OfType<CitaAtendida>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idCita = Id,
                idLead = Id,
                agencia = Match.Type("LOJA"),
                fechaHora = Cuando,
            },
            consumidor == "ms12-asignacion" ? async e => await RecibirEnAsignacionAsync(e) : Traducir
        );
    }

    [Theory]
    [InlineData("ms05-leads", true)]
    [InlineData("ms12-asignacion", true)]
    [InlineData("ms14-auditoria", true)]
    [InlineData("ms14-auditoria", false)]
    public async Task MS06_publica_el_envio_y_la_resolucion_como_los_esperan(string consumidor, bool resuelta)
    {
        var publicador = new Solicitudes.PublicadorEnMemoria();
        var repositorio = new Solicitudes.RepositorioEnMemoria(publicador);
        var solicitud = await Solicitudes.Datos.PrecalificadaAsync();
        var asesor = Guid.NewGuid();
        repositorio.Sembrar(solicitud);
        repositorio.Agregar(
            July.Services.Solicitudes.Models.AsesorLead.Nuevo(solicitud.IdLead, asesor, DateTimeOffset.UtcNow)
        );
        await new EnviarAResolucionManejador(repositorio, publicador, TimeProvider.System).HandleAsync(
            new(solicitud.IdSolicitud, asesor),
            Cancelacion
        );
        await new ResolverSolicitudManejador(repositorio, publicador, TimeProvider.System).HandleAsync(
            new(solicitud.IdSolicitud, EstadoSolicitud.Aprobada, Guid.NewGuid()),
            Cancelacion
        );

        if (resuelta)
        {
            await CumplirAsync<SolicitudResuelta>(
                consumidor,
                "ms06-solicitud",
                publicador.Eventos.OfType<SolicitudResuelta>().Single(),
                new
                {
                    id = Id,
                    ocurridoEn = Cuando,
                    idSolicitud = Id,
                    idLead = Id,
                    estado = Match.Regex("APROBADA", "^(APROBADA|NEGADA)$"),
                },
                consumidor switch
                {
                    "ms05-leads" => RecibirEnLeadsAsync,
                    "ms12-asignacion" => async e => await RecibirEnAsignacionAsync(e),
                    _ => Traducir,
                }
            );
        }
        else
        {
            await CumplirAsync<SolicitudEnResolucion>(
                consumidor,
                "ms06-solicitud",
                publicador.Eventos.OfType<SolicitudEnResolucion>().Single(),
                new
                {
                    id = Id,
                    ocurridoEn = Cuando,
                    idSolicitud = Id,
                    idLead = Id,
                },
                Traducir
            );
        }
    }

    [Fact]
    public async Task MS12_publica_AsesorAsignado_como_MS06_lo_espera() =>
        await CumplirAsync<AsesorAsignado>(
            "ms06-solicitud",
            "ms12-asignacion",
            new AsesorAsignado(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow.AddHours(1)
            ),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idAsesor = Id,
                fechaAsignacion = Cuando,
            },
            async leido =>
            {
                var repositorio = new Solicitudes.RepositorioEnMemoria(new Solicitudes.PublicadorEnMemoria());
                await new RegistrarAsesorManejador(repositorio).HandleAsync(new(leido), Cancelacion);
                repositorio.Asesores.Should().ContainKey(leido.IdLead);
            }
        );

    private static async Task CierraLaConversacionAsync(LeadCerrado evento)
    {
        var conversaciones = new Conversaciones.ConversacionesEnMemoria();
        var conversacion = July.Services.Conversaciones.Models.Conversacion.Abrir(
            evento.IdProspecto,
            TipoCanal.Whatsapp,
            null,
            DateTimeOffset.UtcNow
        );
        typeof(July.Services.Conversaciones.Models.Conversacion)
            .GetProperty(nameof(July.Services.Conversaciones.Models.Conversacion.IdConversacion))!
            .SetValue(conversacion, evento.IdConversacion);
        conversaciones.Conversaciones.Add(conversacion);

        (await new CerrarConversacionManejador(conversaciones).HandleAsync(new(evento.IdConversacion), Cancelacion))
            .Exito.Should()
            .BeTrue();
        conversacion.Estado.Should().Be(EstadoConversacion.Cerrada);
    }

    private static async Task CierraLasCitasAsync(LeadCerrado evento)
    {
        var agenda = new Agenda.AgendaEnMemoria();
        await new July.Services.Agenda.Features.CerrarLead.V1.CerrarLeadManejador(agenda).HandleAsync(
            new(evento),
            Cancelacion
        );
        await ((July.Services.Agenda.Contracts.ICitaRepositorio)agenda).GuardarAsync(Cancelacion);
        agenda.Asesores[evento.IdLead].CerradoEn.Should().NotBeNull();
    }

    private static async Task CierraLaFichaAsync(LeadCerrado evento)
    {
        var fichas = new Entrega.FichasEnMemoria();
        await new July.Services.Entrega.Features.RecibirEvento.V1.RecibirEventoManejador(
            fichas,
            TimeProvider.System
        ).HandleAsync(new(evento), Cancelacion);
        fichas.Filas.Single().CerradoEn.Should().NotBeNull();
    }

    private static async Task RecibirEnLeadsAsync(SolicitudResuelta evento)
    {
        var repositorio = new Leads.RepositorioEnMemoria(new Leads.PublicadorEnMemoria());
        var lead = Leads.Datos.Lead();
        typeof(July.Services.Leads.Models.Lead)
            .GetProperty(nameof(July.Services.Leads.Models.Lead.IdLead))!
            .SetValue(lead, evento.IdLead);
        repositorio.Leads.Add(lead);

        (
            await new July.Services.Leads.Features.RegistrarDecision.V1.RegistrarResolucionManejador(
                repositorio
            ).HandleAsync(new(evento), Cancelacion)
        )
            .Valor.Should()
            .BeTrue();
    }

    private static async Task RecibirEnAsignacionAsync(IntegrationEvent evento)
    {
        var memoria = new Asignaciones.AsignacionesEnMemoria();
        (
            await new July.Services.Asignacion.Features.RecibirEvento.V1.RecibirEventoManejador(
                memoria,
                memoria,
                TimeProvider.System,
                Options.Create(new OpcionesAsignacion())
            ).HandleAsync(new(evento), Cancelacion)
        )
            .Exito.Should()
            .BeTrue();
    }

    private static Task Traducir<T>(T evento)
        where T : IntegrationEvent
    {
        Traduccion
            .Traducir(evento.ClaveEnrutamiento, JsonSerializer.SerializeToUtf8Bytes(evento, Pactos.Json))
            .Anotaciones.Should()
            .NotBeEmpty();
        return Task.CompletedTask;
    }

    private static async Task CumplirAsync<T>(
        string consumidor,
        string proveedor,
        IntegrationEvent evento,
        object forma,
        Func<T, Task> consumir
    )
    {
        const string Descripcion = "un evento del cierre";
        var config = Pactos.Configuracion();
        await Pact.V4(consumidor, proveedor, config)
            .WithMessageInteractions()
            .ExpectsToReceive(Descripcion)
            .WithJsonContent(forma)
            .VerifyAsync<JsonElement>(async cable => await consumir(cable.Deserialize<T>(Pactos.Json)!));
        ContratosMensajeTests.Verificar(
            Pactos.Archivo(config, consumidor, proveedor),
            proveedor,
            (Descripcion, evento)
        );
    }
}
