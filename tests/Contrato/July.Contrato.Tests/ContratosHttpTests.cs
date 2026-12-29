using System.Net;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Shared.Extensions;
using July.Services.Comprension.Shared.Extensions;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Shared.Clients;
using July.Services.Entrega.Shared.Extensions;
using July.Services.Leads.Contracts;
using July.Services.Leads.Shared.Extensions;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.Shared.Extensions;
using July.Services.Shared.Enumeraciones;
using July.Services.Simulaciones.Shared.Extensions;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.Shared.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PactNet;
using PactNet.Matchers;
using PactNet.Verifier;
using Tests.Shared.Api;
using Tests.Shared.Seguridad;
using Catalogo = July.Services.Catalogo.TestShared;
using Comprension = July.Services.Comprension.TestShared;
using Entrega = July.Services.Entrega.TestShared;
using Leads = July.Services.Leads.TestShared;
using Prospectos = July.Services.Prospectos.TestShared;
using Simulacion = July.Services.Simulaciones.TestShared;
using Simulaciones = July.Services.Simulaciones;
using Solicitud = July.Services.Solicitudes.Shared.Clients;
using Solicitudes = July.Services.Solicitudes;

namespace July.Contrato.Tests;

/// <summary>
/// Las llamadas HTTP de MS-02, las de MS-03, MS-05 y MS-07 a MS-08 y las de MS-06 a MS-04, MS-07 y MS-08. El consumidor es su cliente real; el proveedor, la API del servicio en Kestrel con
/// dobles en sus puertos.
/// </summary>
public sealed class ContratosHttpTests
{
    private const string Consumidor = "ms02-conversacion";
    private const string Comprension_ = "ms03-comprension";
    private const string Prospectos_ = "ms04-prospectos";
    private const string Leads_ = "ms05-leads";
    private const string Catalogo_ = "ms08-catalogo";
    private const string Solicitud_ = "ms06-solicitud";
    private const string Simulacion_ = "ms07-simulacion";
    private const string Necesidad = "Necesito un crédito para mi negocio";
    private const string Version = "v1";
    private const string TelefonoNuevo = "0990000001";
    private const string TelefonoSembrado = "0990000002";

    private const string Condiciones = "5000 a 24 meses para mercadería";

    private static readonly Guid Escenario = new("33333333-3333-3333-3333-333333333331");
    private static readonly Guid SolicitudSimulada = new("33333333-3333-3333-3333-333333333332");
    private static readonly Guid Conversacion = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid NuevoWhatsapp = new("22222222-2222-2222-2222-222222222221");
    private static readonly Guid NuevoWeb = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Sembrado = new("22222222-2222-2222-2222-222222222223");

    private static readonly Guid Socio = new("22222222-2222-2222-2222-222222222224");
    private static readonly Guid LeadSembrado = new("44444444-4444-4444-4444-444444444444");
    private static readonly Guid SolicitudNueva = new("55555555-5555-5555-5555-555555555551");
    private static readonly Guid SolicitudVacia = new("55555555-5555-5555-5555-555555555552");
    private static readonly Guid SolicitudConError = new("55555555-5555-5555-5555-555555555553");
    private static readonly Guid SolicitudResumida = new("55555555-5555-5555-5555-555555555554");
    private static readonly Guid SolicitudPorConfirmar = new("55555555-5555-5555-5555-555555555555");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS02_fija_lo_que_espera_de_MS03() => (await PactoComprensionAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS02_fija_lo_que_espera_de_MS04() => (await PactoProspectosAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS02_fija_lo_que_espera_de_MS05() => (await PactoLeadsAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS02_fija_lo_que_espera_de_MS06() => (await PactoSolicitudAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS06_cumple_el_pacto_con_MS02()
    {
        var publicador = new Solicitudes.TestShared.PublicadorEnMemoria();
        var repositorio = new Solicitudes.TestShared.RepositorioEnMemoria(publicador);
        repositorio.Sembrar(Solicitudes.TestShared.Datos.Solicitud(id: SolicitudVacia));
        repositorio.Sembrar(Solicitudes.TestShared.Datos.Solicitud(id: SolicitudConError));
        foreach (var id in new[] { SolicitudResumida, SolicitudPorConfirmar })
        {
            var completa = await Solicitudes.TestShared.Datos.CompletaAsync();
            typeof(SolicitudCredito).GetProperty(nameof(SolicitudCredito.IdSolicitud))!.SetValue(completa, id);
            repositorio.Sembrar(completa);
        }

        await VerificarAsync(
            await PactoSolicitudAsync(),
            Solicitud_,
            builder =>
            {
                builder.Services.AddSolicitudCasosDeUso();
                builder.Services.AddSingleton<ISolicitudRepositorio>(repositorio);
                builder.Services.AddSingleton<IEventPublisher>(publicador);
                builder.Services.AddSingleton<Solicitudes.Contracts.IProspectos>(
                    new Solicitudes.TestShared.ProspectosFalso()
                );
                builder.Services.AddSingleton<Solicitudes.Contracts.ICatalogoLineas>(
                    new Solicitudes.TestShared.CatalogoFalso()
                );
                builder.Services.AddSingleton<Solicitudes.Contracts.ISimulaciones>(
                    new Solicitudes.TestShared.SimulacionesFalso()
                );
            },
            app => app.MapSolicitudEndpoints()
        );

        repositorio.Filas.Should().ContainKey(SolicitudNueva);
    }

    [Fact]
    public async Task MS05_fija_lo_que_espera_de_MS08() => (await PactoCatalogoDeLeadsAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS08_cumple_el_pacto_con_MS05() =>
        await VerificarCatalogoAsync(await PactoCatalogoDeLeadsAsync(), Leads_);

    [Fact]
    public async Task MS03_cumple_el_pacto_con_MS02()
    {
        var publicador = new Comprension.PublicadorEnMemoria();
        var llm = new Comprension.LlmFalso();
        llm.Responder = _ =>
            Task.FromResult(
                llm.Mensajes[^1].Text.Contains("mercadería", StringComparison.Ordinal)
                    ? Comprension.Datos.Respuesta(monto: "5000", plazo: "24", destino: "mercadería")
                    : Comprension.Datos.Respuesta()
            );
        await VerificarAsync(
            await PactoComprensionAsync(),
            Comprension_,
            builder =>
            {
                builder.Services.AddComprensionCasosDeUso();
                builder.Services.AddSingleton<IChatClient>(llm);
                builder.Services.AddSingleton<July.Services.Comprension.Features.DetectarIntencion.V1.ICatalogoLineas>(
                    new Comprension.CatalogoEnMemoria()
                );
                builder.Services.AddSingleton<IEventPublisher>(publicador);
            },
            app => app.MapComprensionEndpoints()
        );

        publicador.Eventos.Should().HaveCount(3);
    }

    [Fact]
    public async Task MS04_cumple_el_pacto_con_MS02()
    {
        var repositorio = new Prospectos.RepositorioEnMemoria();
        var sembrado = Prospecto.Crear(Sembrado, TipoCanal.Whatsapp, TelefonoSembrado);
        sembrado.RegistrarConsentimiento(true, Version);
        repositorio.Agregar(sembrado);
        var socio = Prospecto.Crear(Socio, TipoCanal.Whatsapp, "0990000003");
        socio.RegistrarConsentimiento(true, Version);
        socio.RegistrarIdentidad("Ana Prueba", "0100000009", "ana@prueba.ec", null);
        socio.CompletarDesdeCore(CondicionSocio.Socio, null);
        repositorio.Agregar(socio);
        var core = new Prospectos.CoreFalso();

        await VerificarAsync(
            await PactoProspectosAsync(),
            Prospectos_,
            builder =>
            {
                builder.Services.AddProspectosCasosDeUso();
                builder.Services.AddSingleton<IProspectoRepositorio>(repositorio);
                builder.Services.AddSingleton<ISistemaCore>(core);
                builder.Services.AddSingleton<IEventPublisher>(new Prospectos.PublicadorEnMemoria());
            },
            app => app.MapProspectosEndpoints()
        );

        core.Llamadas.Should().Be(1);
    }

    [Fact]
    public async Task MS05_cumple_el_pacto_con_MS02()
    {
        var publicador = new Leads.PublicadorEnMemoria();
        var repositorio = new Leads.RepositorioEnMemoria(publicador);
        var lead = Leads.Datos.Lead();
        typeof(July.Services.Leads.Models.Lead)
            .GetProperty(nameof(July.Services.Leads.Models.Lead.IdLead))!
            .SetValue(lead, LeadSembrado);
        repositorio.Leads.Add(lead);
        await VerificarAsync(
            await PactoLeadsAsync(),
            Leads_,
            builder =>
            {
                builder.Services.AddLeadsCasosDeUso();
                builder.Services.AddSingleton<ILeadRepositorio>(repositorio);
                builder.Services.AddSingleton<IEventPublisher>(publicador);
                builder.Services.AddSingleton<July.Services.Leads.Contracts.ICatalogoLineas>(new Leads.CatalogoFalso());
            },
            app => app.MapLeadsEndpoints()
        );

        repositorio.Leads.Should().ContainSingle(l => l.IdConversacion == Conversacion);
    }

    [Fact]
    public async Task MS11_cumple_el_pacto_con_MS12()
    {
        const string Ms11 = "ms11-entrega";
        const string Ms12 = "ms12-asignacion";
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms12, Ms11, config).WithHttpInteractions();
        pacto
            .UponReceiving("la regla de prioridad vigente")
            .WithRequest(HttpMethod.Get, "/v1/reglas-prioridad/vigente")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { parametros = new { maxReactivaciones = Match.Regex("2", "^[0-9]+$") } });
        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new July.Services.Asignacion.Shared.Clients.CriteriosPrioridadHttp(http);
            (await cliente.MaxReactivacionesAsync(Cancelacion)).Should().Be(2);
        });

        var fichas = new Entrega.FichasEnMemoria();
        var reglas = new Entrega.ReglasEnMemoria();
        reglas.Filas.Add(Entrega.Datos.Regla());
        await VerificarAsync(
            Pactos.Archivo(config, Ms12, Ms11),
            Ms11,
            builder =>
            {
                builder.Services.AddEntregaCasosDeUso();
                builder.Services.AddSingleton<July.Services.Entrega.Contracts.IReglaRepositorio>(reglas);
                builder.Services.AddSingleton<July.Services.Entrega.Contracts.IFichaRepositorio>(fichas);
                builder.Services.AddSingleton<IEventPublisher>(fichas);
                builder.Services.AddSingleton<July.Services.Entrega.Contracts.ISincronizacionRepositorio>(
                    new Entrega.SincronizacionesEnMemoria(fichas)
                );
            },
            app => app.MapEntregaEndpoints(),
            Ms12
        );
    }

    [Fact]
    public async Task MS02_fija_lo_que_espera_de_MS08() =>
        (await PactoCatalogoDeConversacionAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS03_fija_lo_que_espera_de_MS08() =>
        (await PactoCatalogoDeComprensionAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS08_cumple_el_pacto_con_MS02() =>
        await VerificarCatalogoAsync(await PactoCatalogoDeConversacionAsync(), Consumidor);

    [Fact]
    public async Task MS08_cumple_el_pacto_con_MS03() =>
        await VerificarCatalogoAsync(await PactoCatalogoDeComprensionAsync(), Comprension_);

    [Fact]
    public async Task MS06_fija_lo_que_espera_de_MS04() =>
        (await PactoProspectosDeSolicitudAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS06_fija_lo_que_espera_de_MS08() =>
        (await PactoCatalogoDeSolicitudAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS04_cumple_el_pacto_con_MS06()
    {
        var repositorio = new Prospectos.RepositorioEnMemoria();
        var sembrado = Prospecto.Crear(Sembrado, TipoCanal.Whatsapp, TelefonoSembrado);
        sembrado.RegistrarConsentimiento(true, Version);
        sembrado.RegistrarIdentidad("Ana Prueba", "0100000009", "ana@prueba.ec", null);
        repositorio.Agregar(sembrado);

        await VerificarAsync(
            await PactoProspectosDeSolicitudAsync(),
            Prospectos_,
            builder =>
            {
                builder.Services.AddProspectosCasosDeUso();
                builder.Services.AddSingleton<IProspectoRepositorio>(repositorio);
                builder.Services.AddSingleton<ISistemaCore>(new Prospectos.CoreFalso());
                builder.Services.AddSingleton<IEventPublisher>(new Prospectos.PublicadorEnMemoria());
            },
            app => app.MapProspectosEndpoints(),
            Solicitud_
        );
    }

    [Fact]
    public async Task MS08_cumple_el_pacto_con_MS06() =>
        await VerificarCatalogoAsync(await PactoCatalogoDeSolicitudAsync(), Solicitud_);

    [Fact]
    public async Task MS07_fija_lo_que_espera_de_MS08() =>
        (await PactoCatalogoDeSimulacionAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS08_cumple_el_pacto_con_MS07() =>
        await VerificarCatalogoAsync(await PactoCatalogoDeSimulacionAsync(), Simulacion_);

    [Fact]
    public async Task MS06_fija_lo_que_espera_de_MS07() => (await PactoSimulacionAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS07_cumple_el_pacto_con_MS06()
    {
        var publicador = new Simulacion.PublicadorEnMemoria();
        var repositorio = new Simulacion.RepositorioEnMemoria(publicador);
        repositorio.Sembrar(Simulacion.Datos.Simulacion(id: Escenario, solicitud: SolicitudSimulada));

        await VerificarAsync(
            await PactoSimulacionAsync(),
            Simulacion_,
            builder =>
            {
                builder.Services.AddSimulacionCasosDeUso();
                builder.Services.AddSingleton<Simulaciones.Contracts.ISimulacionRepositorio>(repositorio);
                builder.Services.AddSingleton<Simulaciones.Contracts.ICatalogoLineas>(new Simulacion.CatalogoFalso());
                builder.Services.AddSingleton<IEventPublisher>(publicador);
            },
            app => app.MapSimulacionEndpoints(),
            Solicitud_
        );
    }

    internal static async Task VerificarAsync(
        FileInfo pacto,
        string proveedor,
        Action<WebApplicationBuilder> registrar,
        Action<WebApplication> mapear,
        string consumidor = Consumidor,
        string? token = null
    )
    {
        await using var api = await ApiEnMemoria.IniciarAsync(
            proveedor,
            builder =>
            {
                builder.AddServiceDefaults();
                registrar(builder);
            },
            app =>
            {
                mapear(app);
                app.MapDefaultEndpoints();
            }
        );
        using var verificador = new PactVerifier(proveedor, new PactVerifierConfig { LogLevel = PactLogLevel.Warn });
        verificador
            .WithHttpEndpoint(api.Cliente.BaseAddress!)
            .WithFileSource(pacto)
            .WithCustomHeader("Authorization", "Bearer " + (token ?? TokensPrueba.ParaServicio(consumidor, proveedor)))
            .Verify();
    }

    private static async Task<FileInfo> PactoSimulacionAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Solicitud_, Simulacion_, config).WithHttpInteractions();
        pacto
            .UponReceiving("la lectura de una simulación")
            .WithRequest(HttpMethod.Get, $"/v1/simulaciones/{Escenario}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { idSolicitud = SolicitudSimulada, linea = "MICRO" });

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            (await new Solicitud.SimulacionesHttp(http).ObtenerAsync(Escenario, Cancelacion))
                .Should()
                .Be(new SimulacionLeida(SolicitudSimulada, "MICRO"));
        });
        return Pactos.Archivo(config, Solicitud_, Simulacion_);
    }

    private static async Task<FileInfo> PactoCatalogoDeSimulacionAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Simulacion_, Catalogo_, config).WithHttpInteractions();
        var linea = new
        {
            codigo = "MICRO",
            idLineaVersion = Match.Type(Guid.Empty),
            version = Match.Type("v1"),
            tasa = Match.Decimal(0.16m),
            plazos = Match.MinType(12, 1),
            montoMinimo = Match.Number(500),
            montoMaximo = Match.Number(20000),
            seguroTasaMensual = Match.Number(0),
            cargosFijos = Match.Number(0),
        };
        pacto
            .UponReceiving("la línea vigente completa")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(linea);
        pacto
            .UponReceiving("las condiciones con su línea")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO/condiciones")
            .WithQuery("monto", "1000")
            .WithQuery("plazo", "12")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { motivo = (string?)null, linea });

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new Simulaciones.Shared.Clients.CatalogoLineasHttp(http);
            (await cliente.ObtenerAsync("MICRO", Cancelacion))!.Tasa.Should().Be(0.16m);
            var condiciones = await cliente.CondicionesAsync("MICRO", 1000, 12, Cancelacion);
            (condiciones!.Motivo, condiciones.Linea.Codigo).Should().Be((null, "MICRO"));
        });
        return Pactos.Archivo(config, Simulacion_, Catalogo_);
    }

    private static async Task<FileInfo> PactoProspectosDeSolicitudAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Solicitud_, Prospectos_, config).WithHttpInteractions();
        pacto
            .UponReceiving("la lectura de la identidad")
            .WithRequest(HttpMethod.Get, $"/v1/prospectos/{Sembrado}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    nombres = Match.Type("Ana Prueba"),
                    cedula = Match.Type("0100000009"),
                    correo = Match.Type("ana@prueba.ec"),
                    telefono = Match.Type(TelefonoSembrado),
                }
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            (await new Solicitud.ProspectosHttp(http).IdentidadAsync(Sembrado, Cancelacion))
                .Should()
                .Be(new IdentidadProspecto("Ana Prueba", "0100000009", "ana@prueba.ec", TelefonoSembrado));
        });
        return Pactos.Archivo(config, Solicitud_, Prospectos_);
    }

    private static async Task<FileInfo> PactoCatalogoDeSolicitudAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Solicitud_, Catalogo_, config).WithHttpInteractions();
        pacto
            .UponReceiving("la línea vigente")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { nombre = Match.Type("Microcrédito"), montoMinimo = Match.Number(500) });
        pacto
            .UponReceiving("unas condiciones que valen")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO/condiciones")
            .WithQuery("monto", "1000")
            .WithQuery("plazo", "12")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { motivo = (string?)null });
        pacto
            .UponReceiving("un monto fuera de la línea")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO/condiciones")
            .WithQuery("monto", "100")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { motivo = Match.Type("El monto para Microcrédito va de 500 a 20000 dólares.") });
        pacto
            .UponReceiving("una línea que no está vigente")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/NADA")
            .WillRespond()
            .WithStatus(HttpStatusCode.NotFound);

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new Solicitud.CatalogoLineasHttp(http);
            (await cliente.ObtenerAsync("MICRO", Cancelacion)).Should().Be(new LineaVigente("Microcrédito", 500));
            (await cliente.CondicionesAsync("MICRO", 1000, 12, Cancelacion))!.Motivo.Should().BeNull();
            (await cliente.CondicionesAsync("MICRO", 100, null, Cancelacion))!.Motivo.Should().NotBeNull();
            (await cliente.ObtenerAsync("NADA", Cancelacion)).Should().BeNull();
        });
        return Pactos.Archivo(config, Solicitud_, Catalogo_);
    }

    private static async Task VerificarCatalogoAsync(FileInfo pacto, string consumidor)
    {
        var repositorio = new Catalogo.RepositorioEnMemoria();
        repositorio.Sembrar(Catalogo.Datos.Version());

        await VerificarAsync(
            pacto,
            Catalogo_,
            builder =>
            {
                builder.Services.AddCatalogoCasosDeUso();
                builder.Services.AddSingleton<ILineaRepositorio>(repositorio);
                builder.Services.AddSingleton<IEventPublisher>(new Catalogo.PublicadorEnMemoria());
            },
            app => app.MapCatalogoEndpoints(),
            consumidor
        );
    }

    private static async Task<FileInfo> PactoCatalogoDeConversacionAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Consumidor, Catalogo_, config).WithHttpInteractions();
        pacto
            .UponReceiving("las líneas vigentes")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(Match.MinType(new { codigo = "MICRO", nombre = "Microcrédito" }, 1));
        pacto
            .UponReceiving("las condiciones de una línea")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    montoMinimo = Match.Number(500),
                    montoMaximo = Match.Number(20000),
                    plazos = Match.MinType(12, 1),
                }
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new CatalogoLineasHttp(http);
            (await cliente.VigentesAsync(Cancelacion)).Should().Equal(new LineaOferta("MICRO", "Microcrédito"));
            var linea = await cliente.ObtenerAsync("MICRO", Cancelacion);
            (linea.MontoMinimo, linea.MontoMaximo).Should().Be((500, 20000));
            linea.Plazos.Should().NotBeEmpty();
        });
        return Pactos.Archivo(config, Consumidor, Catalogo_);
    }

    private static async Task<FileInfo> PactoCatalogoDeComprensionAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Comprension_, Catalogo_, config).WithHttpInteractions();
        pacto
            .UponReceiving("las líneas vigentes con sus palabras clave")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                Match.MinType(
                    new
                    {
                        codigo = "MICRO",
                        nombre = "Microcrédito",
                        palabrasClave = Match.MinType("negocio", 1),
                    },
                    1
                )
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var linea = (
                await new July.Services.Comprension.Shared.Clients.CatalogoLineasHttp(http).VigentesAsync(Cancelacion)
            )
                .Should()
                .ContainSingle()
                .Which;
            (linea.Codigo, linea.Nombre).Should().Be(("MICRO", "Microcrédito"));
            linea.PalabrasClave.Should().Equal("negocio");
        });
        return Pactos.Archivo(config, Comprension_, Catalogo_);
    }

    private static async Task<FileInfo> PactoComprensionAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Consumidor, Comprension_, config).WithHttpInteractions();
        pacto
            .UponReceiving("un mensaje que pide un crédito de una línea vigente")
            .WithRequest(HttpMethod.Post, "/v1/intenciones")
            .WithJsonBody(new { idConversacion = Conversacion, texto = Necesidad })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { intencion = "CREDITO", lineaCodigo = Match.Type("MICRO") });
        pacto
            .UponReceiving("un mensaje sin línea reconocida")
            .WithRequest(HttpMethod.Post, "/v1/intenciones")
            .WithJsonBody(new { idConversacion = Conversacion, texto = "hola" })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { intencion = "DESCONOCIDA", lineaCodigo = (string?)null });
        pacto
            .UponReceiving("un mensaje con las condiciones del crédito")
            .WithRequest(HttpMethod.Post, "/v1/intenciones")
            .WithJsonBody(new { idConversacion = Conversacion, texto = Condiciones })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    monto = Match.Number(5000),
                    plazo = Match.Number(24),
                    destino = Match.Type("mercadería"),
                }
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new ComprensionHttp(http);
            (await cliente.DetectarAsync(Conversacion, Necesidad, Cancelacion))
                .Should()
                .Be(new IntencionRespuesta(Intencion.Credito, "MICRO"));
            (await cliente.DetectarAsync(Conversacion, "hola", Cancelacion))
                .Should()
                .Be(new IntencionRespuesta(Intencion.Desconocida, null));
            var condiciones = await cliente.DetectarAsync(Conversacion, Condiciones, Cancelacion);
            (condiciones.Monto, condiciones.Plazo, condiciones.Destino).Should().Be((5000, 24, "mercadería"));
        });
        return Pactos.Archivo(config, Consumidor, Comprension_);
    }

    private static async Task<FileInfo> PactoProspectosAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Consumidor, Prospectos_, config).WithHttpInteractions();
        pacto
            .UponReceiving("el alta de un prospecto de WhatsApp")
            .WithRequest(HttpMethod.Post, "/v1/prospectos")
            .WithJsonBody(
                new
                {
                    idProspecto = NuevoWhatsapp,
                    canal = "WHATSAPP",
                    telefono = TelefonoNuevo,
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { idProspecto = Match.Type(NuevoWhatsapp), telefono = Match.Type(TelefonoNuevo) });
        pacto
            .UponReceiving("el alta de un prospecto de la web")
            .WithRequest(HttpMethod.Post, "/v1/prospectos")
            .WithJsonBody(
                new
                {
                    idProspecto = NuevoWeb,
                    canal = "WEB",
                    telefono = (string?)null,
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { idProspecto = Match.Type(NuevoWeb), telefono = (string?)null });
        pacto
            .UponReceiving("la lectura de un prospecto")
            .WithRequest(HttpMethod.Get, $"/v1/prospectos/{Sembrado}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { idProspecto = Match.Type(Sembrado), telefono = Match.Type(TelefonoSembrado) });
        pacto
            .UponReceiving("la aceptación del aviso")
            .WithRequest(HttpMethod.Post, $"/v1/prospectos/{Sembrado}/consentimiento")
            .WithJsonBody(new { aceptado = true, versionAviso = Version })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);
        pacto
            .UponReceiving("la consulta de socio")
            .WithRequest(HttpMethod.Post, $"/v1/prospectos/{Sembrado}/consulta-socio")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);

        pacto
            .UponReceiving("la lectura de un socio con sus datos")
            .WithRequest(HttpMethod.Get, $"/v1/prospectos/{Socio}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    idProspecto = Match.Type(Socio),
                    telefono = Match.Type("0990000003"),
                    nombres = Match.Type("Ana Prueba"),
                    cedula = Match.Type("0100000009"),
                    correo = Match.Type("ana@prueba.ec"),
                    condicionSocio = "SOCIO",
                    consentimientoAceptado = true,
                }
            );
        pacto
            .UponReceiving("un dato de identidad válido")
            .WithRequest(HttpMethod.Patch, $"/v1/prospectos/{Sembrado}/identidad")
            .WithJsonBody(new { nombres = "Ana Prueba" })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);
        pacto
            .UponReceiving("un correo no válido")
            .WithRequest(HttpMethod.Patch, $"/v1/prospectos/{Sembrado}/identidad")
            .WithJsonBody(new { correo = "x" })
            .WillRespond()
            .WithStatus(HttpStatusCode.BadRequest)
            // WithJsonBody fija application/json y el problema llega como problem+json.
            .WithBody(
                """{"codigo":"MS04.VALIDACION","title":"La petición no es válida."}""",
                "application/problem+json"
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new ProspectosHttp(http);
            var socio = await cliente.ObtenerAsync(Socio, Cancelacion);
            socio.ConsentimientoAceptado.Should().BeTrue();
            (socio.Nombres, socio.Cedula, socio.Correo, socio.CondicionSocio)
                .Should()
                .Be(("Ana Prueba", "0100000009", "ana@prueba.ec", CondicionSocio.Socio));
            (await cliente.RegistrarIdentidadAsync(Sembrado, CampoSolicitud.Nombres, "Ana Prueba", Cancelacion))
                .Should()
                .BeNull();
            (await cliente.RegistrarIdentidadAsync(Sembrado, CampoSolicitud.Correo, "x", Cancelacion))!
                .Codigo.Should()
                .Be("MS04.VALIDACION");
            (await cliente.CrearAsync(NuevoWhatsapp, TipoCanal.Whatsapp, TelefonoNuevo, Cancelacion))
                .Should()
                .Be(new ProspectoRespuesta(NuevoWhatsapp, TelefonoNuevo));
            (await cliente.CrearAsync(NuevoWeb, TipoCanal.Web, null, Cancelacion))
                .Should()
                .Be(new ProspectoRespuesta(NuevoWeb, null));
            (await cliente.ObtenerAsync(Sembrado, Cancelacion))
                .Should()
                .Be(new ProspectoRespuesta(Sembrado, TelefonoSembrado));
            await cliente.RegistrarConsentimientoAsync(Sembrado, true, Version, Cancelacion);
            await cliente.ConsultarSocioAsync(Sembrado, Cancelacion);
        });
        return Pactos.Archivo(config, Consumidor, Prospectos_);
    }

    private static async Task<FileInfo> PactoLeadsAsync()
    {
        const string Numero = "PJL-ABCD2345";
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Consumidor, Leads_, config).WithHttpInteractions();
        pacto
            .UponReceiving("el registro de un lead")
            .WithRequest(HttpMethod.Post, "/v1/leads")
            .WithJsonBody(
                new
                {
                    idProspecto = Sembrado,
                    idConversacion = Conversacion,
                    linea = "MICRO",
                    necesidad = Necesidad,
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    idLead = Match.Type(LeadSembrado),
                    numeroSeguimiento = Match.Regex(Numero, "^PJL-[2-9A-HJKMNP-Z]{8}$"),
                }
            );
        pacto
            .UponReceiving("el inicio de la captura")
            .WithRequest(HttpMethod.Post, $"/v1/leads/{LeadSembrado}/captura")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);
        pacto
            .UponReceiving("la línea que elige el prospecto")
            .WithRequest(HttpMethod.Put, $"/v1/leads/{LeadSembrado}/linea")
            .WithJsonBody(new { linea = "CONSUMO" })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);

        pacto
            .UponReceiving("la lectura del lead para una plantilla de cita")
            .WithRequest(HttpMethod.Get, $"/v1/leads/{LeadSembrado}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    idConversacion = Match.Type(Conversacion),
                    linea = Match.Type("MICRO"),
                    estado = Match.Type("NUEVO"),
                }
            );

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new LeadsHttp(http);
            var leido = await cliente.ObtenerAsync(LeadSembrado, Cancelacion);
            (leido.Linea, leido.Estado).Should().Be(("MICRO", July.Services.Shared.Enumeraciones.EstadoLead.Nuevo));
            (await cliente.RegistrarAsync(Sembrado, Conversacion, "MICRO", Necesidad, Cancelacion))
                .Should()
                .Be(new LeadRespuesta(LeadSembrado, Numero));
            await cliente.IniciarCapturaAsync(LeadSembrado, Cancelacion);
            await cliente.ElegirLineaAsync(LeadSembrado, "CONSUMO", Cancelacion);
        });
        return Pactos.Archivo(config, Consumidor, Leads_);
    }

    private static async Task<FileInfo> PactoCatalogoDeLeadsAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Leads_, Catalogo_, config).WithHttpInteractions();
        pacto
            .UponReceiving("una línea vigente")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);
        pacto
            .UponReceiving("una línea que no está vigente")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/NADA")
            .WillRespond()
            .WithStatus(HttpStatusCode.NotFound);

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new July.Services.Leads.Shared.Clients.CatalogoLineasHttp(http);
            (await cliente.VigenteAsync("MICRO", Cancelacion)).Should().BeTrue();
            (await cliente.VigenteAsync("NADA", Cancelacion)).Should().BeFalse();
        });
        return Pactos.Archivo(config, Leads_, Catalogo_);
    }

    private static async Task<FileInfo> PactoSolicitudAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Consumidor, Solicitud_, config).WithHttpInteractions();
        pacto
            .UponReceiving("el inicio de una solicitud")
            .WithRequest(HttpMethod.Post, "/v1/solicitudes")
            .WithJsonBody(
                new
                {
                    idSolicitud = SolicitudNueva,
                    idLead = LeadSembrado,
                    idProspecto = Sembrado,
                    linea = "MICRO",
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { estado = "EN_CAPTURA" });
        pacto
            .UponReceiving("la consulta del campo pendiente")
            .WithRequest(HttpMethod.Get, $"/v1/solicitudes/{SolicitudVacia}/campo-pendiente")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { campoPendiente = "MONTO" });
        pacto
            .UponReceiving("un monto que no se entiende")
            .WithRequest(HttpMethod.Put, $"/v1/solicitudes/{SolicitudConError}/datos")
            .WithJsonBody(new { datos = new[] { new { campo = "MONTO", valor = "mucho" } } })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    errores = Match.MinType(new { campo = "MONTO", motivo = "Necesito el monto en números." }, 1),
                    campoPendiente = "MONTO",
                }
            );
        pacto
            .UponReceiving("el resumen de una solicitud completa")
            .WithRequest(HttpMethod.Get, $"/v1/solicitudes/{SolicitudResumida}/resumen")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { resumen = Match.Type("Monto: 5000") });
        pacto
            .UponReceiving("la confirmación de la solicitud")
            .WithRequest(HttpMethod.Post, $"/v1/solicitudes/{SolicitudPorConfirmar}/confirmacion")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new SolicitudesHttp(http);
            (await cliente.IniciarAsync(SolicitudNueva, LeadSembrado, Sembrado, "MICRO", Cancelacion))
                .Valor!.Estado.Should()
                .Be(EstadoSolicitud.EnCaptura);
            (await cliente.CampoPendienteAsync(SolicitudVacia, Cancelacion)).Should().Be(CampoSolicitud.Monto);
            var registro = await cliente.RegistrarAsync(
                SolicitudConError,
                [new(CampoSolicitud.Monto, "mucho")],
                Cancelacion
            );
            registro.Errores.Should().ContainSingle().Which.Campo.Should().Be(CampoSolicitud.Monto);
            registro.CampoPendiente.Should().Be(CampoSolicitud.Monto);
            (await cliente.ResumenAsync(SolicitudResumida, Cancelacion)).Should().NotBeEmpty();
            await cliente.ConfirmarAsync(SolicitudPorConfirmar, Cancelacion);
        });
        return Pactos.Archivo(config, Consumidor, Solicitud_);
    }
}
