using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Canales.Contracts;
using July.Services.Canales.Features;
using July.Services.Canales.Shared.Clients;
using July.Services.Canales.Shared.Extensions;
using July.Services.Canales.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Canales.EndToEndTests;

/// <summary>La API de MS-01 con dobles en sus puertos y el verificador de firma real.</summary>
public sealed class CanalesApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms01-canales";
    private const string Sesiones = "/v1/canales/web/sesiones";
    private const string Mensajes = "/v1/canales/web/mensajes";
    private const string Webhook = "/v1/canales/whatsapp/webhook";
    private const string Secreto = "secreto-de-prueba";
    private const string Conexion = "/v1/canales/web/conexion";

    private static readonly string Cuerpo =
        $$$"""{"entry":[{"changes":[{"value":{"messages":[{"id":"w1","from":"{{{Datos.TelefonoMeta}}}","timestamp":"1798124400","type":"text","text":{"body":"Hola"}}]}}]}]}""";

    private readonly Reloj _reloj = new();
    private readonly ColaEnMemoria _cola = new();
    private readonly SalidaWebEnMemoria _salida = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await IniciarAsync(Environments.Production, omitir: false);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Abrir_sesion_y_enviar_un_mensaje_responden_200_y_202_tambien_si_se_repite()
    {
        var token = await AbrirAsync();

        using var primero = await WebAsync(token, new { idExterno = "m1", contenido = "Hola" });
        using var repetido = await WebAsync(token, new { idExterno = "m1", contenido = "Hola" });

        primero.StatusCode.Should().Be(HttpStatusCode.Accepted);
        repetido.StatusCode.Should().Be(HttpStatusCode.Accepted);
        _cola.Pendientes.Should().ContainSingle();
    }

    [Theory]
    [InlineData(Sesiones, "{}")]
    [InlineData(Sesiones, "{mal")]
    [InlineData(Sesiones, "")]
    [InlineData(Mensajes, "{\"idExterno\":\"m\"}")]
    [InlineData(Mensajes, "{mal")]
    public async Task Una_peticion_web_no_valida_es_400(string ruta, string cuerpo)
    {
        using var respuesta = await PublicarAsync(ruta, cuerpo);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS01.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("inventado")]
    public async Task Sin_una_sesion_valida_el_mensaje_es_401(string? token)
    {
        using var respuesta = await WebAsync(token, new { idExterno = "m1", contenido = "Hola" });

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized, "MS01.SESION_INVALIDA", Cancelacion);
    }

    [Fact]
    public async Task Sin_JWT_interno_todo_es_401()
    {
        _api.Autenticar(null);
        foreach (var ruta in new[] { Sesiones, Mensajes, Webhook })
        {
            using var respuesta = await PublicarAsync(ruta, "{}");
            respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var conexion = await _api.Cliente.GetAsync(new Uri(Conexion, UriKind.Relative), Cancelacion);
        conexion.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var conectar = () => ConectarAsync(autenticado: false);
        await conectar.Should().ThrowAsync<WebSocketException>();
    }

    [Theory]
    [InlineData("Development", false, false)]
    [InlineData("Production", false, false)]
    [InlineData("Production", true, false)]
    [InlineData("Development", true, true)]
    public async Task La_firma_del_webhook_esta_cerrada_salvo_en_desarrollo_y_pidiendolo(
        string entorno,
        bool omitir,
        bool acepta
    )
    {
        await _api.DisposeAsync();
        _api = await IniciarAsync(entorno, omitir);

        using var respuesta = await PublicarAsync(Webhook, Cuerpo);

        if (acepta)
        {
            respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
            _cola.Pendientes.Should().ContainSingle();
        }
        else
        {
            await respuesta.DebeSerProblemaAsync(HttpStatusCode.Unauthorized, "MS01.FIRMA_INVALIDA", Cancelacion);
            _cola.Pendientes.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task El_webhook_firmado_se_encola_en_produccion_y_alterado_es_401()
    {
        using var firmado = await FirmadoAsync(Cuerpo, Cuerpo);
        using var alterado = await FirmadoAsync(Cuerpo.Replace("Hola", "Otro"), Cuerpo);

        firmado.StatusCode.Should().Be(HttpStatusCode.OK);
        await alterado.DebeSerProblemaAsync(HttpStatusCode.Unauthorized, "MS01.FIRMA_INVALIDA", Cancelacion);
        _cola.Pendientes.Should().ContainSingle().Which.Mensaje!.Contenido.Should().Be("Hola");
    }

    [Fact]
    public async Task El_webhook_firmado_pero_viejo_responde_200_sin_encolar()
    {
        _reloj.Ahora = _reloj.Ahora.AddMinutes(6);

        using var respuesta = await FirmadoAsync(Cuerpo, Cuerpo);

        // Con un error, Meta lo reenviaría durante días.
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        _cola.Pendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task El_webhook_ilegible_o_demasiado_grande_es_400()
    {
        await _api.DisposeAsync();
        _api = await IniciarAsync(Environments.Development, omitir: true);

        using var ilegible = await PublicarAsync(Webhook, "{mal");
        using var grande = await PublicarAsync(Webhook, "{}".PadRight((256 * 1024) + 1));

        await ilegible.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS01.VALIDACION", Cancelacion);
        await grande.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS01.CUERPO_DEMASIADO_GRANDE", Cancelacion);
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    [Fact]
    public async Task La_conexion_sin_WebSocket_es_400()
    {
        using var respuesta = await _api.Cliente.GetAsync(new Uri(Conexion, UriKind.Relative), Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS01.VALIDACION", Cancelacion);
    }

    [Fact]
    public async Task Con_un_token_valido_llega_lo_pendiente_y_lo_nuevo_y_con_desde_se_retoma()
    {
        var token = await AbrirAsync();
        await DejarAsync(token, "uno");
        string primero;
        using (var socket = await ConectarAsync())
        {
            await EnviarAsync(socket, new { tokenSesion = token });
            var uno = await RecibirAsync(socket);
            primero = uno.GetProperty("id").GetString()!;
            uno.GetProperty("mensaje").GetProperty("contenido").GetString().Should().Be("uno");
            uno.GetProperty("mensaje").GetProperty("tipo").GetString().Should().Be("TEXTO");
            await DejarAsync(token, "dos");
            (await RecibirAsync(socket)).GetProperty("mensaje").GetProperty("contenido").GetString().Should().Be("dos");
            using var plazo = Plazo();
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, plazo.Token);
            socket.CloseStatus.Should().Be(WebSocketCloseStatus.NormalClosure);
        }

        await DejarAsync(token, "tres");
        using var otra = await ConectarAsync();
        await EnviarAsync(otra, new { tokenSesion = token, desde = primero });

        (await RecibirAsync(otra)).GetProperty("mensaje").GetProperty("contenido").GetString().Should().Be("dos");
        (await RecibirAsync(otra)).GetProperty("mensaje").GetProperty("contenido").GetString().Should().Be("tres");
    }

    [Theory]
    [InlineData("{\"tokenSesion\":\"inventado\"}")]
    [InlineData("{\"tokenSesion\":\"\"}")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("no es json")]
    public async Task Un_saludo_no_valido_cierra_con_1008(string saludo)
    {
        using var socket = await ConectarAsync();
        await TextoAsync(socket, saludo);

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.PolicyViolation);
    }

    [Theory]
    [InlineData("$")]
    [InlineData("1-2-3")]
    [InlineData("-1")]
    public async Task Una_posicion_no_valida_cierra_con_1008(string desde)
    {
        using var socket = await ConectarAsync();
        await EnviarAsync(socket, new { tokenSesion = await AbrirAsync(), desde });

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.PolicyViolation);
    }

    [Fact]
    public async Task Un_saludo_de_mas_de_4_KB_cierra_con_1008()
    {
        using var socket = await ConectarAsync();
        await TextoAsync(socket, new string(' ', 4097));

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.PolicyViolation);
    }

    [Fact]
    public async Task Sin_primer_mensaje_en_5_segundos_cierra_con_1008()
    {
        using var socket = await ConectarAsync();

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.PolicyViolation);
    }

    [Fact]
    public async Task No_admite_mas_mensajes_del_cliente()
    {
        var token = await AbrirAsync();
        using var socket = await ConectarAsync();
        await EnviarAsync(socket, new { tokenSesion = token });
        await TextoAsync(socket, "otro");

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.PolicyViolation);
    }

    [Fact]
    public async Task Al_vencer_la_sesion_se_cierra_con_1008()
    {
        var token = await AbrirAsync();
        await DejarAsync(token, "uno");
        using var socket = await ConectarAsync();
        await EnviarAsync(socket, new { tokenSesion = token });
        await RecibirAsync(socket);

        _reloj.Ahora = _reloj.Ahora.AddHours(24);

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.PolicyViolation);
    }

    [Fact]
    public async Task Un_fallo_al_leer_la_salida_cierra_con_1011_aunque_sea_un_tiempo_agotado()
    {
        _salida.FallaAlLeer = new TimeoutException();
        using var socket = await ConectarAsync();
        await EnviarAsync(socket, new { tokenSesion = await AbrirAsync() });

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.InternalServerError);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Al_parar_el_host_se_cierra_limpio(bool conSaludo)
    {
        var token = await AbrirAsync();
        await DejarAsync(token, "uno");
        using var socket = await ConectarAsync();
        if (conSaludo)
        {
            await EnviarAsync(socket, new { tokenSesion = token });
            await RecibirAsync(socket);
        }

        var parada = _api.App.StopAsync(Cancelacion);

        (await CierreAsync(socket)).Should().Be(WebSocketCloseStatus.EndpointUnavailable);
        await parada.WaitAsync(TimeSpan.FromSeconds(10), Cancelacion);
    }

    private static CancellationTokenSource Plazo()
    {
        var plazo = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
        plazo.CancelAfter(TimeSpan.FromSeconds(15));
        return plazo;
    }

    private static Task EnviarAsync(ClientWebSocket socket, object saludo) =>
        TextoAsync(socket, JsonSerializer.Serialize(saludo));

    private static async Task TextoAsync(ClientWebSocket socket, string texto) =>
        await socket.SendAsync(Encoding.UTF8.GetBytes(texto), WebSocketMessageType.Text, true, Cancelacion);

    private static async Task<JsonElement> RecibirAsync(ClientWebSocket socket)
    {
        var bufer = new byte[8192];
        using var plazo = Plazo();
        var parte = await socket.ReceiveAsync(bufer, plazo.Token);
        return JsonElement.Parse(bufer.AsSpan(0, parte.Count));
    }

    private static async Task<WebSocketCloseStatus?> CierreAsync(ClientWebSocket socket)
    {
        var bufer = new byte[8192];
        using var plazo = Plazo();
        var parte = await socket.ReceiveAsync(bufer, plazo.Token);
        parte.MessageType.Should().Be(WebSocketMessageType.Close);
        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, plazo.Token);
        return socket.CloseStatus;
    }

    private async Task<ClientWebSocket> ConectarAsync(bool autenticado = true)
    {
        var socket = new ClientWebSocket();
        if (autenticado)
        {
            socket.Options.SetRequestHeader(
                "Authorization",
                _api.Cliente.DefaultRequestHeaders.Authorization!.ToString()
            );
        }

        var destino = new UriBuilder(_api.Cliente.BaseAddress!) { Scheme = "ws", Path = Conexion };
        await socket.ConnectAsync(destino.Uri, Cancelacion);
        return socket;
    }

    private Task DejarAsync(string token, string contenido) =>
        _salida.DejarAsync(Huella.De(token), new(Guid.NewGuid(), TipoMensaje.Texto, contenido, [], []), Cancelacion);

    private async Task<string> AbrirAsync()
    {
        using var respuesta = await _api.EnviarAsync(
            HttpMethod.Post,
            Sesiones,
            new { paginaOrigen = "https://coop.july.prueba" },
            Cancelacion
        );
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion))
            .GetProperty("tokenSesion")
            .GetString()!;
    }

    private async Task<HttpResponseMessage> WebAsync(string? token, object cuerpo)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, Mensajes) { Content = JsonContent.Create(cuerpo) };
        if (token is not null)
        {
            peticion.Headers.Add("X-Token-Sesion", token);
        }

        return await _api.Cliente.SendAsync(peticion, Cancelacion);
    }

    private async Task<HttpResponseMessage> PublicarAsync(string ruta, string cuerpo)
    {
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");
        return await _api.Cliente.PostAsync(new Uri(ruta, UriKind.Relative), contenido, Cancelacion);
    }

    private async Task<HttpResponseMessage> FirmadoAsync(string cuerpo, string cuerpoFirmado)
    {
        var firma = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secreto), Encoding.UTF8.GetBytes(cuerpoFirmado));
        using var peticion = new HttpRequestMessage(HttpMethod.Post, Webhook)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };
        peticion.Headers.Add("X-Hub-Signature-256", $"sha256={Convert.ToHexStringLower(firma)}");
        return await _api.Cliente.SendAsync(peticion, Cancelacion);
    }

    private async Task<ApiEnMemoria> IniciarAsync(string entorno, bool omitir)
    {
        var api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.Environment.EnvironmentName = entorno;
                // El IHostEnvironment ya registrado no ve el cambio de nombre.
                builder.Services.AddSingleton<IHostEnvironment>(builder.Environment);
                builder.AddServiceDefaults();
                builder.Services.Configure<OpcionesCanales>(o =>
                {
                    o.OmitirFirmaWebhook = omitir;
                    o.SecretoAppWhatsapp = Secreto;
                });
                builder.Services.AddSingleton<TimeProvider>(_reloj);
                builder.Services.AddCanalesCasosDeUso();
                builder.Services.AddSingleton(Datos.Cifrador());
                builder.Services.AddSingleton<IColaEntrada>(_cola);
                builder.Services.AddSingleton<ISesionesWeb>(new SesionesEnMemoria(_reloj));
                builder.Services.AddSingleton<ISalidaWeb>(_salida);
                builder.Services.AddSingleton<IAvisosEspera>(new AvisosEnMemoria(_reloj));
                builder.Services.AddSingleton<ICanalWhatsapp>(new CanalWhatsappEnMemoria());
                builder.Services.AddSingleton<IVerificadorFirmaWhatsapp, VerificadorFirmaWhatsapp>();
                builder.Services.AddSingleton<IEventPublisher>(new OutboxEnMemoria());
            },
            app =>
            {
                app.UseWebSockets();
                app.MapCanalesEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        api.Autenticar(TokensPrueba.ParaServicio("gateway", Audiencia));
        return api;
    }
}
