using System.Net;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Entrega.Features.GenerarFicha.V1;
using July.Services.Entrega.Features.RecibirEvento.V1;
using July.Services.Entrega.Shared.Clients;
using July.Services.Leads.Contracts;
using July.Services.Leads.Features.PrecalificarLead.V1;
using July.Services.Leads.Features.RegistrarDecision.V1;
using July.Services.Leads.Shared.Extensions;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.Shared.Extensions;
using July.Services.Shared.Agenda;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Prospectos;
using July.Services.Simulaciones.Shared.Extensions;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Shared.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PactNet;
using PactNet.Matchers;
using Entrega = July.Services.Entrega.TestShared;
using Leads = July.Services.Leads.TestShared;
using Lecturas = July.Services.Entrega.Contracts;
using Prospectos = July.Services.Prospectos.TestShared;
using Simulacion = July.Services.Simulaciones.TestShared;
using Solicitudes = July.Services.Solicitudes.TestShared;

namespace July.Contrato.Tests;

/// <summary>Las cuatro lecturas de MS-11, lo que consume de MS-05 y MS-10 y su prioridad hacia MS-05.</summary>
public sealed class ContratosEntregaTests
{
    private const string Ms11 = "ms11-entrega";
    private const string Ms04 = "ms04-prospectos";
    private const string Ms05 = "ms05-leads";
    private const string Ms06 = "ms06-solicitud";
    private const string Ms07 = "ms07-simulacion";
    private const string Ms10 = "ms10-agenda";

    private static readonly Guid Prospecto_ = new("55555555-5555-5555-5555-555555555551");
    private static readonly Guid Solicitud = new("55555555-5555-5555-5555-555555555552");
    private static readonly Guid Elegida = new("55555555-5555-5555-5555-555555555553");

    private static readonly object Id = Match.Type(Guid.Empty.ToString());
    private static readonly object Cuando = Match.Type("2026-12-24T15:00:00+00:00");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS04_cumple_el_pacto_con_MS11()
    {
        var repositorio = new Prospectos.RepositorioEnMemoria();
        var prospecto = Prospecto.Crear(Prospecto_, TipoCanal.Whatsapp, "0990000005");
        prospecto.RegistrarConsentimiento(true, "v1");
        prospecto.RegistrarIdentidad("Rosa Prueba", "1100000007", "rosa@prueba.test", null);
        prospecto.CompletarDesdeCore(CondicionSocio.Socio, edad: 35);
        repositorio.Agregar(prospecto);
        var pacto = await PactoAsync(
            Ms04,
            $"/v1/prospectos/{Prospecto_}",
            new
            {
                nombres = Match.Type("Rosa Prueba"),
                cedula = Match.Type("1100000007"),
                telefono = Match.Type("0990000005"),
                correo = Match.Type("rosa@prueba.test"),
                condicionSocio = "SOCIO",
                edad = Match.Integer(35),
                consentimientoAceptado = true,
            },
            async http =>
            {
                var leido = await new ProspectosHttp(http).ObtenerAsync(Prospecto_, Cancelacion);
                (leido!.CondicionSocio, leido.ConsentimientoAceptado).Should().Be((CondicionSocio.Socio, true));
            }
        );

        await ContratosHttpTests.VerificarAsync(
            pacto,
            Ms04,
            builder =>
            {
                builder.Services.AddProspectosCasosDeUso();
                builder.Services.AddSingleton<IProspectoRepositorio>(repositorio);
                builder.Services.AddSingleton<ISistemaCore>(new Prospectos.CoreFalso());
                builder.Services.AddSingleton<IEventPublisher>(new Prospectos.PublicadorEnMemoria());
            },
            app => app.MapProspectosEndpoints(),
            Ms11
        );
    }

    [Fact]
    public async Task MS05_cumple_el_pacto_con_MS11()
    {
        var publicador = new Leads.PublicadorEnMemoria();
        var repositorio = new Leads.RepositorioEnMemoria(publicador);
        var lead = Leads.Datos.EnEstado(EstadoLead.EnGestion);
        lead.ActualizarEstado(EstadoLead.Perdido, "Sin ingresos");
        repositorio.Leads.Add(lead);
        var pacto = await PactoAsync(
            Ms05,
            $"/v1/leads/{lead.IdLead}",
            new
            {
                numeroSeguimiento = Match.Type("PJL-ABCDEFGH"),
                necesidad = Match.Type("Capital"),
                estado = Match.Type("PERDIDO"),
                motivoCierre = Match.Type("Sin ingresos"),
            },
            async http =>
            {
                var leido = (await new LeadsHttp(http).ObtenerAsync(lead.IdLead, Cancelacion))!;
                (leido.NumeroSeguimiento, leido.MotivoCierre).Should().Be(("PJL-ABCDEFGH", "Sin ingresos"));
            }
        );

        await ContratosHttpTests.VerificarAsync(
            pacto,
            Ms05,
            builder =>
            {
                builder.Services.AddLeadsCasosDeUso();
                builder.Services.AddSingleton<ILeadRepositorio>(repositorio);
                builder.Services.AddSingleton<IEventPublisher>(publicador);
                builder.Services.AddSingleton<July.Services.Leads.Contracts.ICatalogoLineas>(new Leads.CatalogoFalso());
            },
            app => app.MapLeadsEndpoints(),
            Ms11
        );
    }

    [Fact]
    public async Task MS06_cumple_el_pacto_con_MS11()
    {
        var publicador = new Solicitudes.PublicadorEnMemoria();
        var repositorio = new Solicitudes.RepositorioEnMemoria(publicador);
        var solicitud = Solicitudes.Datos.Solicitud(id: Solicitud);
        foreach (
            var (campo, valor) in new[]
            {
                (CampoSolicitud.Monto, "5000"),
                (CampoSolicitud.Plazo, "24"),
                (CampoSolicitud.Destino, "Capital de trabajo"),
                (CampoSolicitud.IngresosMensuales, "1400"),
                (CampoSolicitud.ActividadEconomica, "Tienda de abarrotes"),
            }
        )
        {
            await solicitud.RegistrarDatoAsync(campo, valor, (_, _) => Task.FromResult<string?>(null));
        }

        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
        solicitud.Elegir(Elegida, DateTimeOffset.UtcNow);
        repositorio.Sembrar(solicitud);
        var pacto = await PactoAsync(
            Ms06,
            $"/v1/solicitudes/{Solicitud}",
            new
            {
                monto = Match.Number(5000),
                plazo = Match.Integer(24),
                destino = Match.Type("Capital de trabajo"),
                ingresosMensuales = Match.Number(1400),
                ingresosOrigen = Match.Type("DECLARADO"),
                actividadEconomica = Match.Type("Tienda"),
                actividadOrigen = Match.Type("DECLARADO"),
                idSimulacionElegida = Elegida,
            },
            async http =>
                (await new SolicitudesHttp(http).ObtenerAsync(Solicitud, Cancelacion))!
                    .IdSimulacionElegida.Should()
                    .Be(Elegida)
        );

        await ContratosHttpTests.VerificarAsync(
            pacto,
            Ms06,
            builder =>
            {
                builder.Services.AddSolicitudCasosDeUso();
                builder.Services.AddSingleton<ISolicitudRepositorio>(repositorio);
                builder.Services.AddSingleton<IProspectos>(new Solicitudes.ProspectosFalso());
                builder.Services.AddSingleton<July.Services.Solicitudes.Contracts.ICatalogoLineas>(
                    new Solicitudes.CatalogoFalso()
                );
                builder.Services.AddSingleton<July.Services.Solicitudes.Contracts.ISimulaciones>(
                    new Solicitudes.SimulacionesFalso()
                );
                builder.Services.AddSingleton<IEventPublisher>(publicador);
            },
            app => app.MapSolicitudEndpoints(),
            Ms11
        );
    }

    [Fact]
    public async Task MS07_cumple_el_pacto_con_MS11()
    {
        var publicador = new Simulacion.PublicadorEnMemoria();
        var repositorio = new Simulacion.RepositorioEnMemoria(publicador);
        repositorio.Sembrar(Simulacion.Datos.Simulacion(id: Elegida, solicitud: Solicitud));
        var pacto = await PactoAsync(
            Ms07,
            $"/v1/simulaciones/{Elegida}",
            new
            {
                versionLinea = Match.Type("v1"),
                tasa = Match.Number(0.156),
                cuotaMensual = Match.Number(244.82),
                totalPagar = Match.Number(5875.68),
            },
            async http =>
                (await new SimulacionesHttp(http).ObtenerAsync(Elegida, Cancelacion))!.CuotaMensual.Should().Be(244.82m)
        );

        await ContratosHttpTests.VerificarAsync(
            pacto,
            Ms07,
            builder =>
            {
                builder.Services.AddSimulacionCasosDeUso();
                builder.Services.AddSingleton<July.Services.Simulaciones.Contracts.ISimulacionRepositorio>(repositorio);
                builder.Services.AddSingleton<July.Services.Simulaciones.Contracts.ICatalogoLineas>(
                    new Simulacion.CatalogoFalso()
                );
                builder.Services.AddSingleton<IEventPublisher>(publicador);
            },
            app => app.MapSimulacionEndpoints(),
            Ms11
        );
    }

    [Fact]
    public async Task MS05_publica_LeadPrecalificado_como_MS11_lo_espera()
    {
        const string Descripcion = "un lead precalificado";
        var emitida = await ContratosPrecalificacionTests.EmitidaAsync();
        var publicador = new Leads.PublicadorEnMemoria();
        var repositorio = new Leads.RepositorioEnMemoria(publicador);
        var lead = Leads.Datos.Lead();
        repositorio.Leads.Add(lead);
        await new PrecalificarLeadManejador(
            repositorio,
            publicador,
            NullLogger<PrecalificarLeadManejador>.Instance
        ).HandleAsync(new(lead.IdLead, emitida.Resultado, emitida), Cancelacion);

        var pacto = await PactoMensajeAsync<LeadPrecalificado>(
            Ms11,
            Ms05,
            Descripcion,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idProspecto = Id,
                idConversacion = Id,
                linea = Match.Type("MICRO"),
                resultado = Match.Regex("A_REVISAR", "^(APTO|NO_APTO|A_REVISAR)$"),
                idSolicitud = Id,
                idSimulacion = Id,
                capacidadPago = Match.Decimal(210.0m),
                resultadoCondicionado = Match.Type(false),
                factores = Match.MinType("Ya eres socio de la cooperativa.", 1),
                numeroCasoRevision = Match.Type("REV-0123456789"),
                versionReglas = Match.Type("v1"),
            },
            async evento =>
            {
                var fichas = await RecibirAsync(evento);
                var ficha = fichas.Filas.Single();
                (ficha.Entregar, ficha.IdSimulacion).Should().Be((true, evento.IdSimulacion));
            }
        );

        ContratosMensajeTests.Verificar(
            pacto,
            Ms05,
            (Descripcion, publicador.Eventos.OfType<LeadPrecalificado>().Single())
        );
    }

    [Fact]
    public async Task MS10_publica_CitaReservada_como_MS11_la_espera()
    {
        const string Descripcion = "una cita reservada";
        var pacto = await PactoMensajeAsync<CitaReservada>(
            Ms11,
            Ms10,
            Descripcion,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idCita = Id,
                idLead = Id,
                agencia = Match.Type("LOJA"),
                fechaHora = Cuando,
            },
            async evento => (await RecibirAsync(evento)).Filas.Single().Agencia.Should().Be(evento.Agencia)
        );

        ContratosMensajeTests.Verificar(
            pacto,
            Ms10,
            (Descripcion, new CitaReservada(Guid.NewGuid(), Guid.NewGuid(), "LOJA", DateTimeOffset.UtcNow))
        );
    }

    [Fact]
    public async Task MS11_publica_PrioridadCalculada_como_MS05_la_espera()
    {
        const string Descripcion = "una prioridad calculada";
        var fichas = new Entrega.FichasEnMemoria();
        var reglas = new Entrega.ReglasEnMemoria();
        reglas.Filas.Add(Entrega.Datos.Regla());
        var fuentes = new Entrega.FuentesFalsas();
        var precalificado = Entrega.Datos.Precalificado();
        await new RecibirEventoManejador(fichas, TimeProvider.System).HandleAsync(new(precalificado), Cancelacion);
        await new GenerarFichaManejador(
            fichas,
            reglas,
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

        var pacto = await PactoMensajeAsync<PrioridadCalculada>(
            Ms05,
            Ms11,
            Descripcion,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                prioridad = Match.Regex("TIBIO", "^(CALIENTE|TIBIO|FRIO)$"),
                idRegla = Id,
            },
            async evento =>
            {
                var leads = new Leads.RepositorioEnMemoria(new Leads.PublicadorEnMemoria());
                var resultado = await new RegistrarPrioridadManejador(leads).HandleAsync(new(evento), Cancelacion);

                // Sin el lead sembrado: basta con que lea el evento.
                resultado.Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
            }
        );

        ContratosMensajeTests.Verificar(
            pacto,
            Ms11,
            (Descripcion, fichas.Eventos.OfType<PrioridadCalculada>().Single())
        );
    }

    [Fact]
    public async Task MS04_publica_ConsentimientoRetirado_como_MS11_lo_espera()
    {
        const string Descripcion = "un consentimiento retirado";
        var pacto = await PactoMensajeAsync<ConsentimientoRetirado>(
            Ms11,
            Ms04,
            Descripcion,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idProspecto = Id,
                versionAviso = Match.Type("v1"),
                canal = Match.Type("WHATSAPP"),
            },
            async evento => (await RecibirAsync(evento)).Filas.Should().BeEmpty()
        );

        ContratosMensajeTests.Verificar(
            pacto,
            Ms04,
            (Descripcion, new ConsentimientoRetirado(Guid.NewGuid(), "v1", TipoCanal.Whatsapp))
        );
    }

    [Fact]
    public async Task MS11_publica_LeadSincronizado_como_MS05_lo_espera()
    {
        const string Descripcion = "un lead sincronizado";
        var pacto = await PactoMensajeAsync<LeadSincronizado>(
            Ms05,
            Ms11,
            Descripcion,
            new
            {
                id = Id,
                ocurridoEn = Cuando,
                idLead = Id,
                idProspecto = Id,
                idConversacion = Id,
                linea = Match.Type("MICRO"),
                estado = Match.Type("PRECALIFICADO"),
                idCrm = Match.Type("CRM-1"),
            },
            async evento =>
            {
                var leads = new Leads.RepositorioEnMemoria(new Leads.PublicadorEnMemoria());
                var resultado = await new RegistrarCrmManejador(leads).HandleAsync(new(evento), Cancelacion);

                // Sin el lead sembrado: basta con que lea el evento.
                resultado.Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
            }
        );

        ContratosMensajeTests.Verificar(
            pacto,
            Ms11,
            (
                Descripcion,
                new LeadSincronizado(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MICRO", EstadoLead.Precalificado)
                {
                    IdCrm = "CRM-1",
                }
            )
        );
    }

    private static async Task<Entrega.FichasEnMemoria> RecibirAsync(IntegrationEvent evento)
    {
        var fichas = new Entrega.FichasEnMemoria();
        await new RecibirEventoManejador(fichas, TimeProvider.System).HandleAsync(new(evento), Cancelacion);
        return fichas;
    }

    private static async Task<FileInfo> PactoAsync(
        string proveedor,
        string ruta,
        object cuerpo,
        Func<HttpClient, Task> leer
    )
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms11, proveedor, config).WithHttpInteractions();
        pacto
            .UponReceiving("la lectura de la ficha")
            .WithRequest(HttpMethod.Get, ruta)
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(cuerpo);
        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            await leer(http);
        });
        return Pactos.Archivo(config, Ms11, proveedor);
    }

    private static async Task<FileInfo> PactoMensajeAsync<T>(
        string consumidor,
        string proveedor,
        string descripcion,
        object cuerpo,
        Func<T, Task> consumir
    )
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(consumidor, proveedor, config).WithMessageInteractions();
        await pacto
            .ExpectsToReceive(descripcion)
            .WithJsonContent(cuerpo)
            .VerifyAsync<JsonElement>(async cable => await consumir(cable.Deserialize<T>(Pactos.Json)!));
        return Pactos.Archivo(config, consumidor, proveedor);
    }
}
