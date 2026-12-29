using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle.Outbox;
using July.Services.Canales.Contracts;
using July.Services.Canales.Features;
using July.Services.Canales.Features.EnviarMensaje.V1;
using July.Services.Canales.Features.PublicarEntrantes.V1;
using July.Services.Canales.Features.RecibirMensajeWeb.V1;
using July.Services.Canales.Features.RecibirMensajeWhatsapp.V1;
using July.Services.Canales.Shared.Extensions;
using July.Services.Catalogo.Features.AplicarTasa.V1;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.AprobarCambio.V1;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Shared.Canales;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.DependencyInjection;
using PactNet;
using PactNet.Matchers;
using PactNet.Verifier;
using Canales = July.Services.Canales.TestShared;
using Catalogo = July.Services.Catalogo.TestShared;
using Conversaciones = July.Services.Conversaciones.TestShared;

namespace July.Contrato.Tests;

/// <summary>
/// Los mensajes entre MS-01 y MS-02 y el de MS-02 a MS-08. El consumidor los lee como <c>IdempotentConsumer</c> y los atiende su
/// manejador real; el proveedor entrega lo que su código real publica, con la forma del cable
/// (<see cref="OutboxMessage.De"/>).
/// </summary>
public sealed class ContratosMensajeTests
{
    private const string Ms01 = "ms01-canales";
    private const string Ms02 = "ms02-conversacion";
    private const string RecibidoWhatsapp = "un mensaje recibido por WhatsApp";
    private const string RecibidoWeb = "un mensaje recibido por la web";
    private const string EnviarWhatsapp = "un mensaje por enviar por WhatsApp";
    private const string EnviarWeb = "un mensaje por enviar por la web";
    private const string Ms08 = "ms08-catalogo";
    private const string TasaAprobada = "una tasa aprobada";

    private static readonly string Huella = new('a', 64);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS02_fija_lo_que_lee_de_MensajeRecibido() =>
        (await PactoRecibidoAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS01_fija_lo_que_lee_de_EnviarMensaje() => (await PactoEnviarAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS01_publica_MensajeRecibido_como_MS02_lo_espera()
    {
        var whatsapp = await RecibidoPorMs01Async(web: false);
        var web = await RecibidoPorMs01Async(web: true);

        Verificar(await PactoRecibidoAsync(), Ms01, (RecibidoWhatsapp, whatsapp), (RecibidoWeb, web));
    }

    [Fact]
    public async Task MS02_publica_EnviarMensaje_como_MS01_lo_espera()
    {
        var whatsapp = await DichoPorMs02Async(TipoCanal.Whatsapp);
        var web = await DichoPorMs02Async(TipoCanal.Web);

        Verificar(await PactoEnviarAsync(), Ms02, (EnviarWhatsapp, whatsapp), (EnviarWeb, web));
    }

    [Fact]
    public async Task MS08_fija_lo_que_lee_de_ValorPublicado() => (await PactoValorAsync()).Exists.Should().BeTrue();

    [Fact]
    public async Task MS02_publica_ValorPublicado_como_MS08_lo_espera() =>
        Verificar(await PactoValorAsync(), Ms02, (TasaAprobada, await AprobadoPorMs02Async()));

    internal static void Verificar(
        FileInfo pacto,
        string proveedor,
        params (string Descripcion, IntegrationEvent Evento)[] mensajes
    )
    {
        using var verificador = new PactVerifier(proveedor, new PactVerifierConfig { LogLevel = PactLogLevel.Warn });
        verificador
            .WithMessages(
                escenarios =>
                {
                    foreach (var (descripcion, evento) in mensajes)
                    {
                        // El contenido ya es el del cable: como JsonElement, Pact no lo vuelve a interpretar.
                        var contenido = JsonElement.Parse(OutboxMessage.De(evento).Contenido);
                        escenarios.Add(descripcion, () => contenido);
                    }
                },
                Pactos.Json
            )
            .WithFileSource(pacto)
            .Verify();
    }

    /// <summary>Lo que MS-01 publica tras recibirlo por su canal y sacarlo de la cola.</summary>
    internal static async Task<MensajeRecibido> RecibidoPorMs01Async(bool web)
    {
        var outbox = new Canales.OutboxEnMemoria();
        var sesiones = new Canales.SesionesEnMemoria(TimeProvider.System);
        var campanas = new Canales.CampanasEnMemoria();
        campanas.Campanas.Add(Canales.Datos.Campana("NAVIDAD"));
        var servicios = new ServiceCollection().AddLogging().AddCanalesCasosDeUso();
        servicios.AddOptions<OpcionesCanales>();
        servicios.AddSingleton(Canales.Datos.Cifrador());
        servicios.AddSingleton<IColaEntrada>(new Canales.ColaEnMemoria());
        servicios.AddSingleton<ISesionesWeb>(sesiones);
        servicios.AddSingleton<ISalidaWeb>(new Canales.SalidaWebEnMemoria());
        servicios.AddSingleton<IAvisosEspera>(new Canales.AvisosEnMemoria(TimeProvider.System));
        servicios.AddSingleton<ICanalWhatsapp>(new Canales.CanalWhatsappEnMemoria());
        servicios.AddSingleton<IVerificadorFirmaWhatsapp>(new FirmaValida());
        servicios.AddSingleton<ICampanas>(campanas);
        servicios.AddSingleton<IRegistroEntrantes>(outbox);
        servicios.AddSingleton<IEventPublisher>(outbox);
        await using var proveedor = servicios.BuildServiceProvider();
        await using var alcance = proveedor.CreateAsyncScope();
        T Manejador<T>()
            where T : notnull => alcance.ServiceProvider.GetRequiredService<T>();

        if (web)
        {
            const string Token = "token-de-prueba";
            await sesiones.GuardarAsync(
                July.Services.Canales.Features.Huella.De(Token),
                new("https://coop.july.prueba"),
                TimeSpan.FromHours(1),
                Cancelacion
            );
            await Manejador<ICommandHandler<RecibirMensajeWebComando, bool>>()
                .HandleAsync(new(Token, "m1", "Hola"), Cancelacion);
        }
        else
        {
            var cuerpo = $$$"""
                {"entry":[{"changes":[{"value":{"messages":[{"id":"wamid.PRUEBA","from":"{{{Canales.Datos.TelefonoMeta}}}",
                "type":"interactive","interactive":{"button_reply":{"id":"Acepto","title":"Acepto"}},
                "referral":{"source_id":"NAVIDAD"}}]}}]}]}
                """;
            await Manejador<ICommandHandler<RecibirMensajeWhatsappComando, int>>()
                .HandleAsync(new(System.Text.Encoding.UTF8.GetBytes(cuerpo), null), Cancelacion);
        }

        await Manejador<ICommandHandler<PublicarEntrantesComando, int>>().HandleAsync(new(), Cancelacion);
        return outbox.Eventos.OfType<MensajeRecibido>().Single();
    }

    /// <summary>Lo que MS-02 publica al aprobar una tasa.</summary>
    internal static async Task<ValorPublicado> AprobadoPorMs02Async()
    {
        var parametros = new Conversaciones.ParametrosEnMemoria();
        var publicador = new Conversaciones.PublicadorEnMemoria();
        var pendiente = Parametro.Proponer(
            Guid.NewGuid(),
            "tasaMicro",
            "15.60",
            "v1",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow
        );
        parametros.Parametros.Add(pendiente);

        await new AprobarCambioManejador(parametros, publicador).HandleAsync(
            new(pendiente.IdParametro, Guid.NewGuid()),
            Cancelacion
        );

        return publicador.Eventos.OfType<ValorPublicado>().Single();
    }

    private static async Task<FileInfo> PactoValorAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms08, Ms02, config).WithMessageInteractions();
        var id = Match.Type(Guid.Empty.ToString());
        await pacto
            .ExpectsToReceive(TasaAprobada)
            .WithJsonContent(
                new
                {
                    id,
                    ocurridoEn = Match.Type("2026-12-24T15:00:00+00:00"),
                    clave = Match.Regex("tasaMicro", "^tasa[A-Za-z0-9]+$"),
                    valor = Match.Regex("15.60", "^[0-9]{1,2}(\\.[0-9]{1,2})?$"),
                    aprobadoPor = id,
                }
            )
            .VerifyAsync<JsonElement>(async cable =>
            {
                var repositorio = new Catalogo.RepositorioEnMemoria();
                repositorio.Sembrar(Catalogo.Datos.Version(tasa: 0.2m));
                var valor = Leer<ValorPublicado>(cable);

                var resultado = await new AplicarTasaManejador(
                    repositorio,
                    new Catalogo.PublicadorEnMemoria(),
                    TimeProvider.System
                ).HandleAsync(new(valor), Cancelacion);
                repositorio.Confirmar();

                resultado.Valor.Should().BeTrue();
                var vigente = repositorio.Versiones.Single(v => v.Vigente);
                (vigente.Tasa, vigente.PublicadoPor).Should().Be((0.156m, valor.AprobadoPor));
            });
        return Pactos.Archivo(config, Ms08, Ms02);
    }

    private static TEvento Leer<TEvento>(JsonElement cable) => cable.Deserialize<TEvento>(Pactos.Json)!;

    private static async Task<FileInfo> PactoRecibidoAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms02, Ms01, config).WithMessageInteractions();
        var id = Match.Type(Guid.Empty.ToString());
        var whatsapp = new
        {
            id,
            idMensaje = id,
            idExterno = Match.Regex(Huella, "^[0-9a-f]{64}$"),
            canal = "WHATSAPP",
            telefonoCifrado = Match.Type(Conversaciones.Datos.TelefonoCifrado()),
            huellaSesion = (string?)null,
            tipo = "TEXTO",
            contenido = Match.Type("Hola"),
            opciones = Match.MinType("Acepto", 1),
            adjuntos = Array.Empty<string>(),
            fechaHora = Match.Type("2026-12-24T15:00:00+00:00"),
            campanaEtiqueta = Match.Type("NAVIDAD"),
            campanaCodigo = Match.Type("NAVIDAD"),
        };
        var web = new
        {
            id,
            idMensaje = id,
            idExterno = Match.Regex($"{Huella}:m1", "^[0-9a-f]{64}:.{1,63}$"),
            canal = "WEB",
            telefonoCifrado = (string?)null,
            huellaSesion = Match.Regex(Huella, "^[0-9a-f]{64}$"),
            tipo = "TEXTO",
            contenido = Match.Type("Hola"),
            opciones = Array.Empty<string>(),
            adjuntos = Array.Empty<string>(),
            fechaHora = Match.Type("2026-12-24T15:00:00+00:00"),
            campanaEtiqueta = (string?)null,
            campanaCodigo = (string?)null,
        };
        await pacto
            .ExpectsToReceive(RecibidoWhatsapp)
            .WithJsonContent(whatsapp)
            .VerifyAsync<JsonElement>(cable => AtenderAsync(Leer<MensajeRecibido>(cable)));
        await pacto
            .ExpectsToReceive(RecibidoWeb)
            .WithJsonContent(web)
            .VerifyAsync<JsonElement>(cable => AtenderAsync(Leer<MensajeRecibido>(cable)));
        return Pactos.Archivo(config, Ms02, Ms01);
    }

    private static async Task<FileInfo> PactoEnviarAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms01, Ms02, config).WithMessageInteractions();
        var id = Match.Type(Guid.Empty.ToString());
        var telefono = Convert.ToBase64String(Canales.Datos.Cifrador().Cifrar(Canales.Datos.Telefono));
        await pacto
            .ExpectsToReceive(EnviarWhatsapp)
            .WithJsonContent(
                new
                {
                    id,
                    idMensaje = id,
                    idConversacion = id,
                    canal = "WHATSAPP",
                    telefonoCifrado = Match.Type(telefono),
                    huellaSesion = (string?)null,
                    tipo = "TEXTO",
                    contenido = Match.Type("Hola"),
                    opciones = Match.MinType("Acepto", 1),
                    adjuntos = Array.Empty<string>(),
                }
            )
            .VerifyAsync<JsonElement>(cable => EnviarAsync(Leer<EnviarMensaje>(cable)));
        await pacto
            .ExpectsToReceive(EnviarWeb)
            .WithJsonContent(
                new
                {
                    id,
                    idMensaje = id,
                    idConversacion = id,
                    canal = "WEB",
                    telefonoCifrado = (string?)null,
                    huellaSesion = Match.Type(Huella),
                    tipo = "TEXTO",
                    contenido = Match.Type("Hola"),
                    opciones = Match.MinType("Acepto", 1),
                    adjuntos = Array.Empty<string>(),
                }
            )
            .VerifyAsync<JsonElement>(cable => EnviarAsync(Leer<EnviarMensaje>(cable)));
        return Pactos.Archivo(config, Ms01, Ms02);
    }

    private static async Task AtenderAsync(MensajeRecibido mensaje)
    {
        var conversaciones = new Conversaciones.ConversacionesEnMemoria();
        var publicador = new Conversaciones.PublicadorEnMemoria();
        var servicios = new ServiceCollection().AddLogging().AddConversacionCasosDeUso();
        servicios.AddSingleton(Conversaciones.Datos.Cifrador);
        servicios.AddSingleton<IConversacionRepositorio>(conversaciones);
        servicios.AddSingleton<IPlantillaRepositorio>(new Conversaciones.PlantillasEnMemoria());
        servicios.AddSingleton<IParametroRepositorio>(new Conversaciones.ParametrosEnMemoria());
        var prospectos = new Conversaciones.ProspectosDoble();
        servicios.AddSingleton<IProspectos>(prospectos);
        servicios.AddSingleton<ISolicitudes>(new Conversaciones.SolicitudesDoble(prospectos));
        servicios.AddSingleton<ILeads>(new Conversaciones.LeadsDoble());
        servicios.AddSingleton<IComprension>(new Conversaciones.ComprensionDoble());
        servicios.AddSingleton<ICatalogoLineas>(new Conversaciones.CatalogoDoble());
        servicios.AddSingleton<ISimulaciones>(new Conversaciones.SimulacionesDoble());
        servicios.AddSingleton<IPrecalificaciones>(new Conversaciones.PrecalificacionesDoble());
        servicios.AddSingleton<IAgenda>(new Conversaciones.AgendaDoble());
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton<IEventPublisher>(publicador);
        await using var proveedor = servicios.BuildServiceProvider();
        await using var alcance = proveedor.CreateAsyncScope();

        var resultado = await alcance
            .ServiceProvider.GetRequiredService<ICommandHandler<AtenderMensajeComando, bool>>()
            .HandleAsync(new(mensaje), Cancelacion);

        resultado.Valor.Should().BeTrue();
        mensaje.Id.Should().Be(mensaje.IdMensaje);
        conversaciones.Conversaciones.Should().ContainSingle().Which.Canal.Should().Be(mensaje.Canal);
        publicador.Enviados.Should().NotBeEmpty();
    }

    private static async Task EnviarAsync(EnviarMensaje mensaje)
    {
        var whatsapp = new Canales.CanalWhatsappEnMemoria();
        var web = new Canales.SalidaWebEnMemoria();
        var manejador = new EnviarMensajeManejador(
            whatsapp,
            web,
            Canales.Datos.Cifrador(),
            new Canales.OutboxEnMemoria(),
            TimeProvider.System
        );

        (await manejador.HandleAsync(new(mensaje), Cancelacion)).Valor.Should().BeTrue();

        if (mensaje.Canal == TipoCanal.Whatsapp)
        {
            whatsapp.Enviados.Should().ContainSingle().Which.Telefono.Should().Be(Canales.Datos.Telefono);
        }
        else
        {
            web.Mensajes.Should().ContainSingle().Which.Huella.Should().Be(mensaje.HuellaSesion);
        }
    }

    /// <summary>Lo que MS-02 publica al decirle algo al prospecto.</summary>
    private static async Task<EnviarMensaje> DichoPorMs02Async(TipoCanal canal)
    {
        var publicador = new Conversaciones.PublicadorEnMemoria();
        var salida = new Salida(
            publicador,
            new Conversaciones.ProspectosDoble(),
            Conversaciones.Datos.Cifrador,
            TimeProvider.System
        );
        var whatsapp = canal == TipoCanal.Whatsapp;
        var conversacion = Conversacion.Abrir(
            Guid.NewGuid(),
            canal,
            whatsapp ? null : Convert.FromHexString(Huella),
            DateTimeOffset.UtcNow
        );

        await salida.DecirAsync(
            conversacion,
            whatsapp ? new(Conversaciones.Datos.TelefonoCifrado(), null) : new(null, Huella),
            "Hola",
            ["Acepto", "No acepto"],
            Cancelacion
        );

        return publicador.Enviados.Single();
    }

    private sealed class FirmaValida : IVerificadorFirmaWhatsapp
    {
        public bool VerificarAutenticidad(ReadOnlyMemory<byte> cuerpo, string? firma) => true;
    }
}
