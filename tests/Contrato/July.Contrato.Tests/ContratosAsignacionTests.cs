using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Agenda.Features.ConfirmarCita.V1;
using July.Services.Agenda.Features.RegistrarAsesor.V1;
using July.Services.Agenda.Features.ReservarCita.V1;
using July.Services.Agenda.Features.VencerRecordatorio.V1;
using July.Services.Asignacion.Features;
using July.Services.Asignacion.Features.AceptarAsignacion.V1;
using July.Services.Asignacion.Features.ProcesarAsignacion.V1;
using July.Services.Asignacion.Features.ReactivarLead.V1;
using July.Services.Asignacion.Features.RecibirEvento.V1;
using July.Services.Auditoria.Features.RegistrarEvento.V1;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.TraspasarLead.V1;
using July.Services.Leads.Features.RegistrarDecision.V1;
using July.Services.Notificaciones.Features.RecibirAviso.V1;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.Options;
using PactNet;
using PactNet.Matchers;
using Agenda = July.Services.Agenda.TestShared;
using Asignaciones = July.Services.Asignacion.TestShared;
using Conversaciones = July.Services.Conversaciones.TestShared;
using Entrega = July.Services.Entrega.TestShared;
using Leads = July.Services.Leads.TestShared;
using Notificaciones = July.Services.Notificaciones.TestShared;

namespace July.Contrato.Tests;

/// <summary>Lo que MS-12 recibe de MS-10 y MS-11 y lo que sus manejadores reales publican.</summary>
public sealed class ContratosAsignacionTests
{
    private const string Ms05 = "ms05-leads";
    private const string Ms12 = "ms12-asignacion";

    private static readonly object Id = Match.Type(Guid.Empty.ToString());
    private static readonly object Cuando = Match.Type("2026-12-24T15:00:00+00:00");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS11_publica_LeadSincronizado_como_MS12_lo_espera()
    {
        var evento = new LeadSincronizado(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "MICRO",
            EstadoLead.Precalificado
        );

        await CumplirAsync<LeadSincronizado>(Ms12, "ms11-entrega", evento, LeadDelCrm(), async leido =>
            (await RecibirAsync(leido)).Linea.Should().Be("MICRO")
        );
    }

    [Fact]
    public async Task MS11_publica_SincronizacionFallida_como_MS12_la_espera()
    {
        var evento = new SincronizacionFallida(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "MICRO",
            EstadoLead.Precalificado
        );

        await CumplirAsync<SincronizacionFallida>(Ms12, "ms11-entrega", evento, LeadDelCrm(), async leido =>
            (await RecibirAsync(leido)).Linea.Should().Be("MICRO")
        );
    }

    [Fact]
    public async Task MS10_publica_CitaReservada_como_MS12_la_espera()
    {
        var agenda = Agenda.AgendaEnMemoria.Con(Agenda.Datos.Horario());
        await new ReservarCitaManejador(agenda, agenda, agenda, new Agenda.RelojFijo(Agenda.Datos.Ahora)).HandleAsync(
            new(Guid.NewGuid(), Guid.NewGuid(), Agenda.Datos.Agencia, Agenda.Datos.Horario()),
            Cancelacion
        );

        await CumplirAsync<CitaReservada>(
            Ms12,
            "ms10-agenda",
            agenda.Eventos.OfType<CitaReservada>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idCita = Id,
                idLead = Id,
                agencia = Match.Type("LOJA"),
                fechaHora = Cuando,
            },
            async leido => (await RecibirAsync(leido)).Agencia.Should().Be(Agenda.Datos.Agencia)
        );
    }

    [Theory]
    [InlineData(Ms05)]
    [InlineData("ms11-entrega")]
    public async Task MS12_publica_AsesorAsignado_como_lo_esperan(string consumidor)
    {
        var (memoria, _) = await AsignarAsync();

        await CumplirAsync<AsesorAsignado>(
            consumidor,
            Ms12,
            memoria.Eventos.OfType<AsesorAsignado>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idAsesor = Id,
                idRegla = Id,
                fechaAsignacion = Cuando,
                venceEn = Cuando,
            },
            async leido =>
            {
                if (consumidor == Ms05)
                {
                    var publicador = new Leads.PublicadorEnMemoria();
                    var resultado =
                        await new July.Services.Leads.Features.RegistrarDecision.V1.RegistrarAsesorManejador(
                            new Leads.RepositorioEnMemoria(publicador),
                            publicador
                        ).HandleAsync(new(leido), Cancelacion);
                    // Sin el lead sembrado: basta con que lea el evento.
                    resultado.Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
                }
                else
                {
                    var fichas = new Entrega.FichasEnMemoria();
                    await new July.Services.Entrega.Features.RecibirEvento.V1.RecibirEventoManejador(
                        fichas,
                        TimeProvider.System
                    ).HandleAsync(new(leido), Cancelacion);
                    fichas.Filas.Should().ContainSingle();
                }
            }
        );
    }

    [Fact]
    public async Task MS12_publica_AsignacionAceptada_como_MS05_la_espera()
    {
        var aceptada = await AceptadaAsync();

        await CumplirAsync<AsignacionAceptada>(Ms05, Ms12, aceptada, Aceptacion(), async leido =>
        {
            leido.FechaAsignacion.Should().NotBeNull();
            var publicador = new Leads.PublicadorEnMemoria();
            var resultado = await new RegistrarAceptacionManejador(
                new Leads.RepositorioEnMemoria(publicador),
                publicador
            ).HandleAsync(new(leido), Cancelacion);
            resultado.Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
        });
    }

    [Fact]
    public async Task MS12_publica_AsignacionAceptada_como_MS02_la_espera()
    {
        var aceptada = await AceptadaAsync();

        await CumplirAsync<AsignacionAceptada>(
            "ms02-conversacion",
            Ms12,
            aceptada,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idConversacion = Id,
                idAsesor = Id,
            },
            async leido =>
            {
                var publicador = new Conversaciones.PublicadorEnMemoria();
                var salida = new Salida(
                    publicador,
                    new Conversaciones.ProspectosDoble(),
                    Conversaciones.Datos.Cifrador,
                    TimeProvider.System
                );
                var resultado = await new TraspasarLeadManejador(
                    new Conversaciones.ConversacionesEnMemoria(),
                    salida,
                    publicador
                ).HandleAsync(new(leido.IdConversacion, leido.IdAsesor), Cancelacion);
                // Sin la conversación sembrada: basta con que lea el evento.
                resultado.Error.Codigo.Should().Be("MS02.CONVERSACION_NO_ENCONTRADA");
            }
        );
    }

    [Fact]
    public async Task MS12_publica_AsignacionAceptada_como_MS14_la_espera()
    {
        var aceptada = await AceptadaAsync();

        await CumplirAsync<JsonElement>("ms14-auditoria", Ms12, aceptada, Aceptacion(), leido =>
        {
            var traducido = Traduccion.Traducir(AsignacionAceptada.Clave, JsonSerializer.SerializeToUtf8Bytes(leido));
            traducido.Anotaciones.Should().NotBeEmpty();
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task MS12_publica_EnviarAviso_como_MS13_lo_espera()
    {
        var (memoria, _) = await AsignarAsync();

        await CumplirAsync<EnviarAviso>(
            "ms13-notificaciones",
            Ms12,
            memoria.Avisos.Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idColaboradorDestino = Id,
                contenido = Match.Type("Se te asignó un lead."),
            },
            async leido =>
            {
                var avisos = new Notificaciones.AvisosEnMemoria();
                await new RecibirAvisoManejador(avisos, TimeProvider.System).HandleAsync(new(leido), Cancelacion);
                avisos.Filas.Should().ContainSingle();
            }
        );
    }

    [Fact]
    public async Task MS10_publica_RecordatorioVencido_como_MS02_lo_espera() =>
        await CumplirAsync<RecordatorioVencido>(
            "ms02-conversacion",
            "ms10-agenda",
            (await RecordarAsync(horas: 1)).OfType<RecordatorioVencido>().Single(),
            AvisoDeCita(),
            leido =>
            {
                leido.Agencia.Should().Be(Agenda.Datos.Agencia);
                return Task.CompletedTask;
            }
        );

    [Fact]
    public async Task MS10_publica_RecordatorioSinRespuesta_como_MS12_lo_espera() =>
        await CumplirAsync<RecordatorioSinRespuesta>(
            Ms12,
            "ms10-agenda",
            (await RecordarAsync(horas: 26)).OfType<RecordatorioSinRespuesta>().Single(),
            AvisoDeCita(),
            async leido => (await RecibirAsync(leido)).AgenciaCita.Should().Be(Agenda.Datos.Agencia)
        );

    [Theory]
    [InlineData("ms02-conversacion")]
    [InlineData(Ms05)]
    public async Task MS12_publica_ReactivacionSolicitada_como_la_esperan(string consumidor)
    {
        var evento = (await ReactivarAsync(maximo: 2)).OfType<ReactivacionSolicitada>().Single();

        await CumplirAsync<ReactivacionSolicitada>(
            consumidor,
            Ms12,
            evento,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idConversacion = Id,
                idCita = Id,
                intento = Match.Integer(1),
                fechaHora = Cuando,
                agencia = Match.Type("LOJA"),
            },
            leido =>
            {
                leido.Intento.Should().Be(1);
                return Task.CompletedTask;
            }
        );
    }

    [Fact]
    public async Task MS12_publica_ReactivacionesAgotadas_como_MS11_lo_espera()
    {
        var evento = (await ReactivarAsync(maximo: 0)).OfType<ReactivacionesAgotadas>().Single();

        await CumplirAsync<ReactivacionesAgotadas>(
            "ms11-entrega",
            Ms12,
            evento,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idAsesor = Id,
            },
            async leido =>
            {
                var fichas = new Entrega.FichasEnMemoria();
                await new July.Services.Entrega.Features.RecibirEvento.V1.RecibirEventoManejador(
                    fichas,
                    TimeProvider.System
                ).HandleAsync(new(leido), Cancelacion);
                fichas.Filas.Single().ReactivacionesAgotadasEn.Should().NotBeNull();
            }
        );
    }

    [Theory]
    [InlineData(Ms12)]
    [InlineData("ms11-entrega")]
    public async Task MS10_publica_CitaConfirmada_como_la_esperan(string consumidor)
    {
        var agenda = Agenda.AgendaEnMemoria.Con(Agenda.Datos.Horario());
        var reloj = new Agenda.RelojFijo(Agenda.Datos.Ahora);
        var id = Guid.NewGuid();
        await new ReservarCitaManejador(agenda, agenda, agenda, reloj).HandleAsync(
            new(id, Guid.NewGuid(), Agenda.Datos.Agencia, Agenda.Datos.Horario()),
            Cancelacion
        );
        await new ConfirmarCitaManejador(agenda, agenda, agenda, reloj).HandleAsync(new(id), Cancelacion);

        await CumplirAsync<CitaConfirmada>(
            consumidor,
            "ms10-agenda",
            agenda.Eventos.OfType<CitaConfirmada>().Single(),
            AvisoDeCita(),
            async leido =>
            {
                if (consumidor == Ms12)
                {
                    (await RecibirAsync(leido)).Agencia.Should().Be(Agenda.Datos.Agencia);
                }
                else
                {
                    var fichas = new Entrega.FichasEnMemoria();
                    await new July.Services.Entrega.Features.RecibirEvento.V1.RecibirEventoManejador(
                        fichas,
                        TimeProvider.System
                    ).HandleAsync(new(leido), Cancelacion);
                    fichas.Filas.Single().CitaConfirmadaEn.Should().NotBeNull();
                }
            }
        );
    }

    [Fact]
    public async Task MS12_publica_AsesorAsignado_como_MS10_lo_espera()
    {
        var (memoria, _) = await AsignarAsync();

        await CumplirAsync<AsesorAsignado>(
            "ms10-agenda",
            Ms12,
            memoria.Eventos.OfType<AsesorAsignado>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idAsesor = Id,
                idRegla = Id,
                fechaAsignacion = Cuando,
                venceEn = Cuando,
            },
            async leido =>
            {
                var agenda = new Agenda.AgendaEnMemoria();
                await new July.Services.Agenda.Features.RegistrarAsesor.V1.RegistrarAsesorManejador(agenda).HandleAsync(
                    new(leido),
                    Cancelacion
                );
                await agenda.GuardarAsync(Cancelacion);
                agenda.Asesores.Should().ContainKey(leido.IdLead);
            }
        );
    }

    private static object AvisoDeCita() =>
        new
        {
            id = Id,
            ocurridoEn = Cuando,
            idCita = Id,
            idLead = Id,
            agencia = Match.Type("LOJA"),
            fechaHora = Cuando,
        };

    /// <summary>Los eventos del trabajo de MS-10 pasadas <paramref name="horas"/> del recordatorio.</summary>
    private static async Task<IReadOnlyList<IntegrationEvent>> RecordarAsync(int horas)
    {
        var agenda = new Agenda.AgendaEnMemoria();
        var cita = July.Services.Agenda.Models.Cita.Reservar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Agenda.Datos.Agencia,
            Agenda.Datos.Horario(10),
            Agenda.Datos.Ahora
        );
        cita.ProgramarRecordatorio(Agenda.Datos.Ahora.AddHours(1), Agenda.Datos.Ahora);
        agenda.Citas.Add(cita.IdCita, cita);
        var reloj = new Agenda.RelojFijo(Agenda.Datos.Ahora);
        var manejador = new VencerRecordatorioManejador(agenda, agenda, reloj, Options.Create(new OpcionesAgenda()));
        foreach (var hora in new[] { 1, horas })
        {
            reloj.Ahora = Agenda.Datos.Ahora.AddHours(hora);
            await manejador.HandleAsync(new(cita.IdCita), Cancelacion);
        }

        return agenda.Eventos;
    }

    private static async Task<IReadOnlyList<IntegrationEvent>> ReactivarAsync(int maximo)
    {
        var (memoria, lead) = await AsignarAsync();
        await new RecibirEventoManejador(
            memoria,
            memoria,
            TimeProvider.System,
            Options.Create(new OpcionesAsignacion())
        ).HandleAsync(
            new(new RecordatorioSinRespuesta(Guid.NewGuid(), lead, "LOJA", DateTimeOffset.UtcNow.AddDays(3))),
            Cancelacion
        );
        await new ReactivarLeadManejador(
            memoria,
            new Asignaciones.CriteriosDoble { Maximo = maximo },
            memoria,
            TimeProvider.System
        ).HandleAsync(new(lead), Cancelacion);
        return memoria.Eventos;
    }

    private static object LeadDelCrm() =>
        new
        {
            id = Id,
            ocurridoEn = Cuando,
            idLead = Id,
            idProspecto = Id,
            idConversacion = Id,
            linea = Match.Type("MICRO"),
            estado = Match.Type("PRECALIFICADO"),
        };

    private static object Aceptacion() =>
        new
        {
            id = Id,
            ocurridoEn = Cuando,
            idLead = Id,
            idConversacion = Id,
            idAsesor = Id,
            fechaAsignacion = Cuando,
            idRegla = Id,
        };

    private static async Task<July.Services.Asignacion.Models.Asignacion> RecibirAsync(IntegrationEvent evento)
    {
        var memoria = new Asignaciones.AsignacionesEnMemoria();
        await new RecibirEventoManejador(
            memoria,
            memoria,
            TimeProvider.System,
            Options.Create(new OpcionesAsignacion())
        ).HandleAsync(new(evento), Cancelacion);
        return memoria.Filas.Single();
    }

    private static async Task<(Asignaciones.AsignacionesEnMemoria Memoria, Guid Lead)> AsignarAsync()
    {
        var memoria = new Asignaciones.AsignacionesEnMemoria();
        memoria.Reglas.Add(Asignaciones.Datos.Regla());
        memoria.Colaboradores.Add(Asignaciones.Datos.Asesor());
        var sincronizado = Asignaciones.Datos.Sincronizado();
        var recibir = new RecibirEventoManejador(
            memoria,
            memoria,
            TimeProvider.System,
            Options.Create(new OpcionesAsignacion { EsperaCita = TimeSpan.Zero })
        );
        await recibir.HandleAsync(new(sincronizado), Cancelacion);
        await new ProcesarAsignacionManejador(
            memoria,
            memoria,
            new Asignador(memoria, memoria, memoria),
            memoria,
            TimeProvider.System
        ).HandleAsync(new(sincronizado.IdLead), Cancelacion);
        return (memoria, sincronizado.IdLead);
    }

    private static async Task<AsignacionAceptada> AceptadaAsync()
    {
        var (memoria, lead) = await AsignarAsync();
        await new AceptarAsignacionManejador(memoria, memoria, TimeProvider.System).HandleAsync(
            new(lead, memoria.Filas.Single().IdAsesor!.Value),
            Cancelacion
        );
        return memoria.Eventos.OfType<AsignacionAceptada>().Single();
    }

    private static async Task CumplirAsync<T>(
        string consumidor,
        string proveedor,
        IntegrationEvent evento,
        object forma,
        Func<T, Task> consumir
    )
    {
        const string Descripcion = "un evento de la asignación";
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
