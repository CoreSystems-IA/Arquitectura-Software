using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Agenda.Features.ReservarCita.V1;
using July.Services.Auditoria.Features.RegistrarEvento.V1;
using July.Services.Catalogo.Features.AplicarTasa.V1;
using July.Services.Comprension.Features.DetectarIntencion.V1;
using July.Services.Leads.Features.RegistrarLead.V1;
using July.Services.Notificaciones.Features.EntregarAviso.V1;
using July.Services.Prospectos.Features.RegistrarConsentimiento.V1;
using July.Services.Shared.Agenda;
using July.Services.Shared.Canales;
using July.Services.Shared.Catalogo;
using July.Services.Shared.Comprension;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Precalificacion;
using July.Services.Shared.Prospectos;
using July.Services.Shared.Simulaciones;
using July.Services.Shared.Solicitudes;
using July.Services.Simulaciones.Features.CalcularSimulacion.V1;
using July.Services.Solicitudes.Features.ConfirmarSolicitud.V1;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PactNet;
using PactNet.Matchers;
using Agenda = July.Services.Agenda.TestShared;
using Catalogo = July.Services.Catalogo.TestShared;
using Comprension = July.Services.Comprension.TestShared;
using Leads = July.Services.Leads.TestShared;
using Notificaciones = July.Services.Notificaciones.TestShared;
using Prospectos = July.Services.Prospectos.TestShared;
using Simulacion = July.Services.Simulaciones.TestShared;
using Solicitudes = July.Services.Solicitudes.TestShared;

namespace July.Contrato.Tests;

/// <summary>
/// MS-14 como consumidor: un evento por servicio emisor, publicado por su manejador real. El resto de claves lo
/// cubre la prueba de traducción de MS-14.
/// </summary>
public sealed class ContratosAuditoriaTests
{
    private const string Ms14 = "ms14-auditoria";

    private static readonly object Id = Match.Type(Guid.Empty.ToString());
    private static readonly object Cuando = Match.Type("2026-12-24T15:00:00+00:00");
    private static readonly object Texto = Match.Type("MICRO");
    private static readonly object Canal = Match.Regex("WHATSAPP", "^(WHATSAPP|WEB)$");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS01_publica_MensajeRecibido_como_MS14_lo_espera() =>
        await CumplirAsync(
            "ms01-canales",
            await ContratosMensajeTests.RecibidoPorMs01Async(web: false),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idMensaje = Id,
                idExterno = Texto,
                canal = Canal,
                telefonoCifrado = Texto,
                huellaSesion = (string?)null,
                tipo = Match.Type("TEXTO"),
                contenido = Texto,
                opciones = Match.MinType("Acepto", 1),
                adjuntos = Array.Empty<string>(),
                fechaHora = Cuando,
                campanaEtiqueta = Texto,
                campanaCodigo = Texto,
            }
        );

    [Fact]
    public async Task MS02_publica_ValorPublicado_como_MS14_lo_espera() =>
        await CumplirAsync(
            "ms02-conversacion",
            await ContratosMensajeTests.AprobadoPorMs02Async(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idParametro = Id,
                clave = Texto,
                valor = Texto,
                version = Texto,
                publicadoPor = Id,
                aprobadoPor = Id,
            }
        );

    [Fact]
    public async Task MS03_publica_IntencionDetectada_como_MS14_la_espera()
    {
        var publicador = new Comprension.PublicadorEnMemoria();
        await new DetectarIntencionManejador(
            new Comprension.LlmFalso(),
            new Comprension.CatalogoEnMemoria(),
            publicador,
            Options.Create(new OpcionesComprension()),
            NullLogger<DetectarIntencionManejador>.Instance
        ).HandleAsync(new(Guid.NewGuid(), "quiero un crédito para mi negocio"), Cancelacion);

        await CumplirAsync(
            "ms03-comprension",
            publicador.Eventos.OfType<IntencionDetectada>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idConversacion = Id,
                intencion = Match.Type("CREDITO"),
                lineaCodigo = Texto,
            }
        );
    }

    [Fact]
    public async Task MS04_publica_ConsentimientoAceptado_como_MS14_lo_espera()
    {
        var repositorio = new Prospectos.RepositorioEnMemoria();
        var publicador = new Prospectos.PublicadorEnMemoria();
        var prospecto = Prospectos.Datos.Whatsapp();
        repositorio.Agregar(prospecto);
        await new RegistrarConsentimientoManejador(repositorio, publicador).HandleAsync(
            new(prospecto.IdProspecto, true, "v1"),
            Cancelacion
        );

        await CumplirAsync(
            "ms04-prospectos",
            publicador.Eventos.OfType<ConsentimientoAceptado>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idProspecto = Id,
                versionAviso = Texto,
                canal = Canal,
            }
        );
    }

    [Fact]
    public async Task MS05_publica_LeadRegistrado_como_MS14_lo_espera()
    {
        var publicador = new Leads.PublicadorEnMemoria();
        await new RegistrarLeadManejador(new Leads.RepositorioEnMemoria(publicador), publicador).HandleAsync(
            new(Guid.NewGuid(), Guid.NewGuid(), Leads.Datos.Linea, Leads.Datos.Necesidad),
            Cancelacion
        );

        await CumplirAsync(
            "ms05-leads",
            publicador.Eventos.OfType<LeadRegistrado>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idProspecto = Id,
                idConversacion = Id,
                linea = Texto,
                estado = Match.Type("NUEVO"),
            }
        );
    }

    [Fact]
    public async Task MS06_publica_SolicitudConfirmada_como_MS14_la_espera()
    {
        var publicador = new Solicitudes.PublicadorEnMemoria();
        var repositorio = new Solicitudes.RepositorioEnMemoria(publicador);
        var solicitud = await Solicitudes.Datos.CompletaAsync();
        repositorio.Sembrar(solicitud);
        await new ConfirmarSolicitudManejador(repositorio, new Solicitudes.ProspectosFalso(), publicador).HandleAsync(
            new(solicitud.IdSolicitud),
            Cancelacion
        );

        await CumplirAsync(
            "ms06-solicitud",
            publicador.Eventos.OfType<SolicitudConfirmada>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idSolicitud = Id,
                idLead = Id,
                idProspecto = Id,
                linea = Texto,
            }
        );
    }

    [Fact]
    public async Task MS07_publica_SimulacionCalculada_como_MS14_la_espera()
    {
        var publicador = new Simulacion.PublicadorEnMemoria();
        await new CalcularSimulacionManejador(
            new Simulacion.RepositorioEnMemoria(publicador),
            new Simulacion.CatalogoFalso(),
            publicador,
            TimeProvider.System
        ).HandleAsync(new(Guid.NewGuid(), Guid.NewGuid(), "MICRO", 5000, 24), Cancelacion);

        await CumplirAsync(
            "ms07-simulacion",
            publicador.Eventos.OfType<SimulacionCalculada>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idSimulacion = Id,
                idSolicitud = Id,
                linea = Texto,
                versionLinea = Texto,
                monto = Match.Number(5000),
                plazo = Match.Integer(24),
                cuotaMensual = Match.Number(244.82),
                totalPagar = Match.Number(5875.68),
            }
        );
    }

    [Fact]
    public async Task MS08_publica_CatalogoPublicado_como_MS14_lo_espera()
    {
        var repositorio = new Catalogo.RepositorioEnMemoria();
        var publicador = new Catalogo.PublicadorEnMemoria();
        repositorio.Sembrar(Catalogo.Datos.Version(tasa: 0.2m));
        await new AplicarTasaManejador(repositorio, publicador, TimeProvider.System).HandleAsync(
            new(await ContratosMensajeTests.AprobadoPorMs02Async()),
            Cancelacion
        );

        await CumplirAsync(
            "ms08-catalogo",
            publicador.Eventos.OfType<CatalogoPublicado>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                codigo = Texto,
                idLineaVersion = Id,
                version = Texto,
                tasa = Match.Number(0.156),
            }
        );
    }

    [Fact]
    public async Task MS09_publica_PrecalificacionEmitida_como_MS14_la_espera() =>
        await CumplirAsync(
            "ms09-precalificacion",
            await ContratosPrecalificacionTests.EmitidaAsync(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idSolicitud = Id,
                resultado = Match.Regex("A_REVISAR", "^(APTO|NO_APTO|A_REVISAR)$"),
                versionReglas = Texto,
                idSimulacion = Id,
            }
        );

    [Fact]
    public async Task MS10_publica_CitaReservada_como_MS14_la_espera()
    {
        var agenda = Agenda.AgendaEnMemoria.Con(Agenda.Datos.Horario());
        await new ReservarCitaManejador(agenda, agenda, agenda, new Agenda.RelojFijo(Agenda.Datos.Ahora)).HandleAsync(
            new(Guid.NewGuid(), Guid.NewGuid(), Agenda.Datos.Agencia, Agenda.Datos.Horario()),
            Cancelacion
        );

        await CumplirAsync(
            "ms10-agenda",
            agenda.Eventos.OfType<CitaReservada>().Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idCita = Id,
                idLead = Id,
                agencia = Texto,
                fechaHora = Cuando,
            }
        );
    }

    /// <summary>MS-14 fija la forma que sabe traducir y el emisor la cumple con lo que publica.</summary>
    [Fact]
    public async Task MS13_publica_NotificacionEnviada_como_MS14_la_espera()
    {
        var avisos = new Notificaciones.AvisosEnMemoria();
        var aviso = Notificaciones.Datos.Aviso();
        avisos.Agregar(aviso);
        await new EntregarAvisoManejador(
            avisos,
            new Notificaciones.ServicioFalso(),
            avisos,
            new Notificaciones.RelojFijo(Notificaciones.Datos.Ahora),
            Options.Create(new July.Services.Notificaciones.Contracts.OpcionesNotificaciones()),
            NullLogger<EntregarAvisoManejador>.Instance
        ).HandleAsync(new(aviso.Id), Cancelacion);

        await CumplirAsync(
            "ms13-notificaciones",
            avisos.Eventos.Single(),
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idAviso = Id,
                rolDestino = Match.Type("ASESOR"),
                idColaboradorDestino = (string?)null,
                agencia = (string?)null,
                intentos = Match.Integer(1),
            }
        );
    }

    private static async Task CumplirAsync(string proveedor, IntegrationEvent evento, object forma)
    {
        const string Descripcion = "un evento para la bitácora";
        var config = Pactos.Configuracion();
        await Pact.V4(Ms14, proveedor, config)
            .WithMessageInteractions()
            .ExpectsToReceive(Descripcion)
            .WithJsonContent(forma)
            .VerifyAsync<JsonElement>(cable =>
            {
                var traducido = Traduccion.Traducir(
                    evento.ClaveEnrutamiento,
                    JsonSerializer.SerializeToUtf8Bytes(cable)
                );
                traducido.Anotaciones.Should().NotBeEmpty();
                return Task.CompletedTask;
            });

        ContratosMensajeTests.Verificar(Pactos.Archivo(config, Ms14, proveedor), proveedor, (Descripcion, evento));
    }
}
