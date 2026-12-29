using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using July.Services.Canales.Features;
using July.Services.Canales.TestShared;
using July.Services.Shared.Canales;
using Tests.Shared.Seguridad;

namespace July.Flujos.Tests;

/// <summary>Lo que el prospecto ve: texto y botones.</summary>
public sealed record Recibido(string Texto, IReadOnlyList<string> Opciones);

/// <summary>Un prospecto de un canal: escribe y lee lo que July o el asesor le responden, en orden.</summary>
public abstract class Interlocutor
{
    /// <summary>Envía y devuelve la primera respuesta que contiene <paramref name="esperado"/>.</summary>
    public async Task<Recibido> DecirAsync(string texto, string esperado)
    {
        await EscribirAsync(texto);
        return await EsperarAsync(esperado);
    }

    public abstract Task EscribirAsync(string texto);

    public abstract Task<Recibido> EsperarAsync(string esperado);
}

/// <summary>El widget: sesión por HTTP, escritura por POST y lectura por WebSocket.</summary>
public sealed class Widget : Interlocutor, IAsyncDisposable
{
    private readonly HttpClient _http;
    private readonly ClientWebSocket _socket = new();
    private int _enviados;

    private Widget(HttpClient http) => _http = http;

    public byte[] HuellaSesion { get; private set; } = [];

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public static async Task<Widget> AbrirAsync(Plataforma plataforma, string paginaOrigen)
    {
        var jwt = TokensPrueba.ParaServicio("gateway", "ms01-canales");
        var widget = new Widget(Plataforma.Cliente(plataforma.Canales, jwt));
        using var abierta = await widget._http.PostAsJsonAsync(
            new Uri("/v1/canales/web/sesiones", UriKind.Relative),
            new { paginaOrigen },
            Cancelacion
        );
        abierta.EnsureSuccessStatusCode();
        var token = (await abierta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion))
            .GetProperty("tokenSesion")
            .GetString()!;
        widget._http.DefaultRequestHeaders.Add("X-Token-Sesion", token);
        widget.HuellaSesion = Convert.FromHexString(Huella.De(token));
        widget._socket.Options.SetRequestHeader("Authorization", "Bearer " + jwt);
        var destino = new UriBuilder(widget._http.BaseAddress!) { Scheme = "ws", Path = "/v1/canales/web/conexion" };
        await widget._socket.ConnectAsync(destino.Uri, Cancelacion);
        await widget._socket.SendAsync(
            JsonSerializer.SerializeToUtf8Bytes(new { tokenSesion = token }),
            WebSocketMessageType.Text,
            true,
            Cancelacion
        );
        return widget;
    }

    public override async Task EscribirAsync(string texto)
    {
        using var respuesta = await _http.PostAsJsonAsync(
            new Uri("/v1/canales/web/mensajes", UriKind.Relative),
            new { idExterno = $"m{++_enviados}", contenido = texto },
            Cancelacion
        );
        respuesta.EnsureSuccessStatusCode();
    }

    public override async Task<Recibido> EsperarAsync(string esperado)
    {
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
        plazo.CancelAfter(TimeSpan.FromSeconds(60));
        var vistos = new List<string>();
        var bufer = new byte[16 * 1024];
        try
        {
            while (true)
            {
                using var entrada = new MemoryStream();
                WebSocketReceiveResult parte;
                do
                {
                    parte = await _socket.ReceiveAsync(new ArraySegment<byte>(bufer), plazo.Token);
                    entrada.Write(bufer, 0, parte.Count);
                } while (!parte.EndOfMessage);

                var mensaje = JsonElement.Parse(entrada.ToArray()).GetProperty("mensaje");
                var texto = mensaje.GetProperty("contenido").GetString()!;
                if (texto.Contains(esperado, StringComparison.Ordinal))
                {
                    return new(
                        texto,
                        [.. mensaje.GetProperty("opciones").EnumerateArray().Select(o => o.GetString()!)]
                    );
                }

                vistos.Add(texto);
            }
        }
        catch (OperationCanceledException) when (!Cancelacion.IsCancellationRequested)
        {
            throw new TimeoutException($"No llegó «{esperado}». Llegó: {string.Join(" | ", vistos)}");
        }
    }

    public ValueTask DisposeAsync()
    {
        _socket.Dispose();
        _http.Dispose();
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Un teléfono ficticio: escribe por el webhook. Lo que recibe es el comando que MS-02 le manda a MS-01 y que
/// MS-01 confirma entregado a su WhatsApp simulado.
/// </summary>
public sealed class Whatsapp(Plataforma plataforma, string telefono) : Interlocutor
{
    private readonly HashSet<Guid> _leidos = [];
    private int _enviados;

    /// <summary>El <c>wamid</c> real lleva dentro el teléfono en base64.</summary>
    public string Wamid(int numero) =>
        "wamid." + Convert.ToBase64String(Encoding.ASCII.GetBytes(TelefonoMeta)) + numero;

    public int UltimoEnviado => _enviados;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private string TelefonoMeta => "593" + telefono[1..];

    public override Task EscribirAsync(string texto) => WebhookAsync(Wamid(++_enviados), texto);

    /// <summary>Meta reintenta con el mismo identificador.</summary>
    public async Task WebhookAsync(string wamid, string texto, string? anuncio = null)
    {
        using var http = Plataforma.Cliente(plataforma.Canales, TokensPrueba.ParaServicio("gateway", "ms01-canales"));
        var cuerpo = new
        {
            entry = new[]
            {
                new
                {
                    changes = new[]
                    {
                        new
                        {
                            value = new
                            {
                                messages = new[]
                                {
                                    new
                                    {
                                        id = wamid,
                                        from = TelefonoMeta,
                                        timestamp = DateTimeOffset
                                            .UtcNow.ToUnixTimeSeconds()
                                            .ToString(System.Globalization.CultureInfo.InvariantCulture),
                                        type = "text",
                                        text = new { body = texto },
                                        referral = anuncio is null ? null : new { source_id = anuncio },
                                    },
                                },
                            },
                        },
                    },
                },
            },
        };
        using var respuesta = await http.PostAsJsonAsync(
            new Uri("/v1/canales/whatsapp/webhook", UriKind.Relative),
            cuerpo,
            Cancelacion
        );
        respuesta.EnsureSuccessStatusCode();
    }

    public override async Task<Recibido> EsperarAsync(string esperado)
    {
        Recibido? recibido = null;
        await Plataforma.EsperarAsync(
            () =>
            {
                var entregados = plataforma
                    .Broker.Where(e => e.Clave == MensajeEntregado.Clave)
                    .Select(e => e.Cuerpo.GetProperty("idMensaje").GetGuid())
                    .ToHashSet();
                foreach (var comando in plataforma.Broker.Where(e => e.Clave == EnviarMensaje.Clave))
                {
                    var c = comando.Cuerpo;
                    var id = c.GetProperty("idMensaje").GetGuid();
                    var cifrado = c.GetProperty("telefonoCifrado").GetString();
                    var texto = c.GetProperty("contenido").GetString()!;
                    if (
                        cifrado is null
                        || !entregados.Contains(id)
                        || !texto.Contains(esperado, StringComparison.Ordinal)
                        || plataforma.Cifrador.Descifrar(Convert.FromBase64String(cifrado)) != telefono
                        || !_leidos.Add(id)
                    )
                    {
                        continue;
                    }

                    recibido = new(texto, [.. c.GetProperty("opciones").EnumerateArray().Select(o => o.GetString()!)]);
                    return true;
                }

                return false;
            },
            $"el WhatsApp no recibió «{esperado}»"
        );
        return recibido!;
    }
}
