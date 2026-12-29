using System.Net;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Leads.Features.PrecalificarLead.V1;
using July.Services.Precalificaciones.Features.Precalificar.V1;
using July.Services.Precalificaciones.Shared.Clients;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.Shared.Extensions;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Precalificacion;
using July.Services.Simulaciones.Shared.Extensions;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Features.RegistrarPrecalificacion.V1;
using July.Services.Solicitudes.Shared.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PactNet;
using PactNet.Matchers;
using Leads = July.Services.Leads.TestShared;
using Lecturas = July.Services.Precalificaciones.Contracts;
using Precalificacion = July.Services.Precalificaciones.TestShared;
using Prospectos = July.Services.Prospectos.TestShared;
using Simulacion = July.Services.Simulaciones.TestShared;
using Solicitudes = July.Services.Solicitudes.TestShared;

namespace July.Contrato.Tests;

/// <summary>Las tres lecturas de MS-09 y su <c>PrecalificacionEmitida</c> hacia MS-05 y MS-06.</summary>
public sealed class ContratosPrecalificacionTests
{
    private const string Ms09 = "ms09-precalificacion";
    private const string Ms06 = "ms06-solicitud";
    private const string Ms07 = "ms07-simulacion";
    private const string Ms04 = "ms04-prospectos";
    private const string Ms05 = "ms05-leads";
    private const string Emitida = "una precalificación emitida";

    private static readonly Guid Solicitud = new("44444444-4444-4444-4444-444444444441");
    private static readonly Guid Elegida = new("44444444-4444-4444-4444-444444444442");
    private static readonly Guid Prospecto_ = new("44444444-4444-4444-4444-444444444443");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS06_cumple_el_pacto_con_MS09()
    {
        var publicador = new Solicitudes.PublicadorEnMemoria();
        var repositorio = new Solicitudes.RepositorioEnMemoria(publicador);
        repositorio.Sembrar(await ElegidaAsync(Solicitud, Elegida));

        await ContratosHttpTests.VerificarAsync(
            await PactoSolicitudAsync(),
            Ms06,
            builder =>
            {
                builder.Services.AddSolicitudCasosDeUso();
                builder.Services.AddSingleton<ISolicitudRepositorio>(repositorio);
                builder.Services.AddSingleton<IProspectos>(new Solicitudes.ProspectosFalso());
                builder.Services.AddSingleton<ICatalogoLineas>(new Solicitudes.CatalogoFalso());
                builder.Services.AddSingleton<July.Services.Solicitudes.Contracts.ISimulaciones>(
                    new Solicitudes.SimulacionesFalso()
                );
                builder.Services.AddSingleton<IEventPublisher>(publicador);
            },
            app => app.MapSolicitudEndpoints(),
            Ms09
        );
    }

    [Fact]
    public async Task MS07_cumple_el_pacto_con_MS09()
    {
        var publicador = new Simulacion.PublicadorEnMemoria();
        var repositorio = new Simulacion.RepositorioEnMemoria(publicador);
        repositorio.Sembrar(Simulacion.Datos.Simulacion(id: Elegida, solicitud: Solicitud));

        await ContratosHttpTests.VerificarAsync(
            await PactoSimulacionAsync(),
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
            Ms09
        );
    }

    [Fact]
    public async Task MS04_cumple_el_pacto_con_MS09()
    {
        var repositorio = new Prospectos.RepositorioEnMemoria();
        var prospecto = Prospecto.Crear(Prospecto_, TipoCanal.Whatsapp, "0990000003");
        prospecto.RegistrarConsentimiento(true, "v1");
        prospecto.CompletarDesdeCore(CondicionSocio.Socio, edad: 35);
        repositorio.Agregar(prospecto);

        await ContratosHttpTests.VerificarAsync(
            await PactoProspectoAsync(),
            Ms04,
            builder =>
            {
                builder.Services.AddProspectosCasosDeUso();
                builder.Services.AddSingleton<IProspectoRepositorio>(repositorio);
                builder.Services.AddSingleton<ISistemaCore>(new Prospectos.CoreFalso());
                builder.Services.AddSingleton<IEventPublisher>(new Prospectos.PublicadorEnMemoria());
            },
            app => app.MapProspectosEndpoints(),
            Ms09
        );
    }

    [Fact]
    public async Task MS09_publica_PrecalificacionEmitida_como_MS06_la_espera() =>
        ContratosMensajeTests.Verificar(await PactoParaSolicitudAsync(), Ms09, (Emitida, await EmitidaAsync()));

    [Fact]
    public async Task MS09_publica_PrecalificacionEmitida_como_MS05_la_espera() =>
        ContratosMensajeTests.Verificar(await PactoParaLeadsAsync(), Ms09, (Emitida, await EmitidaAsync()));

    /// <summary>Lo que MS-09 publica con un resultado A_REVISAR, que lleva todos los campos.</summary>
    internal static async Task<PrecalificacionEmitida> EmitidaAsync()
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

        return outbox.Eventos.OfType<PrecalificacionEmitida>().Single();
    }

    /// <summary>Confirmada y con el escenario elegido: lo que MS-09 lee y a lo que responde.</summary>
    private static async Task<July.Services.Solicitudes.Models.SolicitudCredito> ElegidaAsync(Guid id, Guid simulacion)
    {
        var solicitud = Solicitudes.Datos.Solicitud(id: id);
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
        solicitud.Elegir(simulacion, DateTimeOffset.UtcNow);
        return solicitud;
    }

    private static async Task<FileInfo> PactoParaSolicitudAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms06, Ms09, config).WithMessageInteractions();
        var id = Match.Type(Guid.Empty.ToString());
        await pacto
            .ExpectsToReceive(Emitida)
            .WithJsonContent(
                new
                {
                    id,
                    ocurridoEn = Match.Type("2026-12-24T15:00:00+00:00"),
                    idLead = id,
                    idSolicitud = id,
                    resultado = Match.Regex("A_REVISAR", "^(APTO|NO_APTO|A_REVISAR)$"),
                    versionReglas = Match.Type("v1"),
                    idSimulacion = id,
                    idRegla = id,
                    capacidadPago = Match.Decimal(210.0m),
                    resultadoCondicionado = Match.Type(false),
                    factores = Match.MinType("Ya eres socio de la cooperativa.", 1),
                    numeroCasoRevision = Match.Type("REV-0123456789"),
                }
            )
            .VerifyAsync<JsonElement>(async cable =>
            {
                var evento = cable.Deserialize<PrecalificacionEmitida>(Pactos.Json)!;
                var publicador = new Solicitudes.PublicadorEnMemoria();
                var repositorio = new Solicitudes.RepositorioEnMemoria(publicador);
                repositorio.Sembrar(await ElegidaAsync(evento.IdSolicitud, evento.IdSimulacion!.Value));

                var resultado = await new RegistrarPrecalificacionManejador(
                    repositorio,
                    NullLogger<RegistrarPrecalificacionManejador>.Instance
                ).HandleAsync(new(evento), Cancelacion);

                resultado.Valor.Should().BeTrue();
            });
        return Pactos.Archivo(config, Ms06, Ms09);
    }

    private static async Task<FileInfo> PactoParaLeadsAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms05, Ms09, config).WithMessageInteractions();
        var id = Match.Type(Guid.Empty.ToString());
        await pacto
            .ExpectsToReceive(Emitida)
            .WithJsonContent(
                new
                {
                    id,
                    idLead = id,
                    idSolicitud = id,
                    resultado = Match.Regex("APTO", "^(APTO|NO_APTO|A_REVISAR)$"),
                    versionReglas = Match.Type("v1"),
                }
            )
            .VerifyAsync<JsonElement>(async cable =>
            {
                var evento = cable.Deserialize<PrecalificacionEmitida>(Pactos.Json)!;
                var publicador = new Leads.PublicadorEnMemoria();
                var repositorio = new Leads.RepositorioEnMemoria(publicador);

                var resultado = await new PrecalificarLeadManejador(
                    repositorio,
                    publicador,
                    NullLogger<PrecalificarLeadManejador>.Instance
                ).HandleAsync(new(evento.IdLead, evento.Resultado), Cancelacion);

                // Sin el lead sembrado: basta con que lea el identificador y el resultado.
                resultado.Error.Codigo.Should().Be("MS05.LEAD_NO_ENCONTRADO");
            });
        return Pactos.Archivo(config, Ms05, Ms09);
    }

    private static async Task<FileInfo> PactoSolicitudAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms09, Ms06, config).WithHttpInteractions();
        pacto
            .UponReceiving("la lectura de una solicitud con escenario elegido")
            .WithRequest(HttpMethod.Get, $"/v1/solicitudes/{Solicitud}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    idLead = Match.Type(Guid.Empty.ToString()),
                    idProspecto = Match.Type(Guid.Empty.ToString()),
                    linea = "MICRO",
                    estado = "CONFIRMADA",
                    ingresosMensuales = Match.Number(1400),
                    idSimulacionElegida = Elegida,
                    simulacionElegidaEn = Match.Type("2026-12-24T15:00:00+00:00"),
                }
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var leida = await new SolicitudesHttp(http).ObtenerAsync(Solicitud, Cancelacion);
            (leida!.Estado, leida.IngresosMensuales, leida.IdSimulacionElegida)
                .Should()
                .Be((EstadoSolicitud.Confirmada, 1400m, Elegida));
        });
        return Pactos.Archivo(config, Ms09, Ms06);
    }

    private static async Task<FileInfo> PactoSimulacionAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms09, Ms07, config).WithHttpInteractions();
        pacto
            .UponReceiving("la lectura de la cuota de una simulación")
            .WithRequest(HttpMethod.Get, $"/v1/simulaciones/{Elegida}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    idSolicitud = Solicitud,
                    linea = "MICRO",
                    cuotaMensual = Match.Number(244.82),
                }
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            (await new SimulacionesHttp(http).ObtenerAsync(Elegida, Cancelacion))
                .Should()
                .Be(new Lecturas.SimulacionLeida(Solicitud, "MICRO", 244.82m));
        });
        return Pactos.Archivo(config, Ms09, Ms07);
    }

    private static async Task<FileInfo> PactoProspectoAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms09, Ms04, config).WithHttpInteractions();
        pacto
            .UponReceiving("la lectura de la edad y la condición")
            .WithRequest(HttpMethod.Get, $"/v1/prospectos/{Prospecto_}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { edad = Match.Integer(35), condicionSocio = "SOCIO" });

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            (await new ProspectosHttp(http).ObtenerAsync(Prospecto_, Cancelacion))
                .Should()
                .Be(new Lecturas.ProspectoLeido(35, CondicionSocio.Socio));
        });
        return Pactos.Archivo(config, Ms09, Ms04);
    }
}
