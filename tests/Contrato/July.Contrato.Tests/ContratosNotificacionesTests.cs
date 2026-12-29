using July.BuildingBlocks.Core.Messaging;
using July.Services.Agenda.Features.ReservarCita.V1;
using July.Services.Conversaciones.Features.ProponerCambio.V1;
using July.Services.Entrega.Features.GenerarFicha.V1;
using July.Services.Entrega.Features.RecibirEvento.V1;
using July.Services.Notificaciones.Features.RecibirAviso.V1;
using July.Services.Precalificaciones.Features.Precalificar.V1;
using July.Services.Prospectos.Features.RegistrarConsentimiento.V1;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.Logging.Abstractions;
using PactNet;
using PactNet.Matchers;
using Agenda = July.Services.Agenda.TestShared;
using Conversaciones = July.Services.Conversaciones.TestShared;
using Entrega = July.Services.Entrega.TestShared;
using Notificaciones = July.Services.Notificaciones.TestShared;
using Precalificacion = July.Services.Precalificaciones.TestShared;
using Prospectos = July.Services.Prospectos.TestShared;

namespace July.Contrato.Tests;

/// <summary>MS-13 como consumidor de <c>EnviarAviso</c>: cada servicio que lo publica, con su manejador real.</summary>
public sealed class ContratosNotificacionesTests
{
    private const string Ms13 = "ms13-notificaciones";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS02_publica_EnviarAviso_como_MS13_lo_espera()
    {
        var publicador = new Conversaciones.PublicadorEnMemoria();
        await new ProponerCambioManejador(
            new Conversaciones.ParametrosEnMemoria(),
            publicador,
            TimeProvider.System
        ).HandleAsync(new(new(Guid.NewGuid(), "tasaMicro", "15.60"), Guid.NewGuid()), Cancelacion);

        await CumplirAsync("ms02-conversacion", publicador.Avisos.Single(), "PRODUCTOS_CREDITO");
    }

    [Fact]
    public async Task MS04_publica_EnviarAviso_como_MS13_lo_espera()
    {
        var repositorio = new Prospectos.RepositorioEnMemoria();
        var prospecto = Prospectos.Datos.ConConsentimiento();
        repositorio.Agregar(prospecto);
        var publicador = new Prospectos.PublicadorEnMemoria();
        await new RegistrarConsentimientoManejador(repositorio, publicador).HandleAsync(
            new(prospecto.IdProspecto, false, "v1"),
            Cancelacion
        );

        await CumplirAsync("ms04-prospectos", publicador.Eventos.OfType<EnviarAviso>().Single(), "PROTECCION_DATOS");
    }

    [Fact]
    public async Task MS09_publica_EnviarAviso_como_MS13_lo_espera()
    {
        var fuentes = Precalificacion.FuentesFalsas.Confirmada(cuota: 200);
        var reglas = new Precalificacion.ReglasEnMemoria();
        reglas.Filas.Add(Precalificacion.Datos.Regla());
        var outbox = new Precalificacion.OutboxEnMemoria();
        await new PrecalificarManejador(
            reglas,
            fuentes,
            fuentes,
            fuentes,
            outbox,
            outbox,
            TimeProvider.System
        ).HandleAsync(new(fuentes.IdSolicitud), Cancelacion);

        await CumplirAsync("ms09-precalificacion", outbox.Eventos.OfType<EnviarAviso>().Single(), "COMITE_CREDITO");
    }

    [Fact]
    public async Task MS10_publica_EnviarAviso_con_su_agencia_como_MS13_lo_espera()
    {
        var agenda = Agenda.AgendaEnMemoria.Con(Agenda.Datos.Horario());
        await new ReservarCitaManejador(agenda, agenda, agenda, new Agenda.RelojFijo(Agenda.Datos.Ahora)).HandleAsync(
            new(Guid.NewGuid(), Guid.NewGuid(), Agenda.Datos.Agencia, Agenda.Datos.Horario()),
            Cancelacion
        );

        await CumplirAsync(
            "ms10-agenda",
            agenda.Eventos.OfType<EnviarAviso>().Single(),
            "AGENCIA",
            Agenda.Datos.Agencia
        );
    }

    [Fact]
    public async Task MS11_publica_EnviarAviso_como_MS13_lo_espera()
    {
        var fichas = new Entrega.FichasEnMemoria();
        var fuentes = new Entrega.FuentesFalsas();
        var precalificado = Entrega.Datos.Precalificado();
        await new RecibirEventoManejador(fichas, TimeProvider.System).HandleAsync(new(precalificado), Cancelacion);
        // Sin criterios publicados avisa al jefe comercial.
        await new GenerarFichaManejador(
            fichas,
            new Entrega.ReglasEnMemoria(),
            fuentes,
            fuentes,
            fuentes,
            fuentes,
            new Entrega.SincronizacionesEnMemoria(fichas),
            fichas,
            TimeProvider.System,
            Entrega.Datos.Cifrador(),
            NullLogger<GenerarFichaManejador>.Instance
        ).HandleAsync(new(precalificado.IdLead), Cancelacion);

        await CumplirAsync("ms11-entrega", fichas.Eventos.OfType<EnviarAviso>().Single(), "JEFE_COMERCIAL");
    }

    private static async Task CumplirAsync(string proveedor, EnviarAviso aviso, string rol, string? agencia = null)
    {
        const string Descripcion = "un aviso por enviar";
        var forma = new Dictionary<string, object?>
        {
            ["id"] = Match.Type(Guid.Empty.ToString()),
            ["ocurridoEn"] = Match.Type("2026-12-24T15:00:00+00:00"),
            ["rolDestino"] = rol,
            ["contenido"] = Match.Type("Hay algo por revisar."),
        };
        if (agencia is not null)
        {
            forma["agencia"] = Match.Type(agencia);
        }

        var config = Pactos.Configuracion();
        await Pact.V4(Ms13, proveedor, config)
            .WithMessageInteractions()
            .ExpectsToReceive(Descripcion)
            .WithJsonContent(forma)
            .VerifyAsync<System.Text.Json.JsonElement>(async cable =>
            {
                var leido = System.Text.Json.JsonSerializer.Deserialize<EnviarAviso>(cable, Pactos.Json)!;
                var avisos = new Notificaciones.AvisosEnMemoria();
                await new RecibirAvisoManejador(avisos, TimeProvider.System).HandleAsync(new(leido), Cancelacion);
                var guardado = avisos.Filas.Single();
                (guardado.RolDestino is { } r ? ValorCls.De(r) : null, guardado.Agencia).Should().Be((rol, agencia));
            });

        ContratosMensajeTests.Verificar(Pactos.Archivo(config, Ms13, proveedor), proveedor, (Descripcion, aviso));
    }
}
