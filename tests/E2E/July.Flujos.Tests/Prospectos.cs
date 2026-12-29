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

    protected static string UltimosRegistros(Plataforma plataforma) =>
        "\nÚltimos registros:\n" + string.Join('\n', plataforma.Registros.Lineas.TakeLast(20));
}

/// <summary>El widget: sesión por HTTP, escritura por POST y lectura por WebSocket.</summary>
public sealed class Widget : Interlocutor, IAsyncDisposable
{
    private readonly Plataforma _plataforma;
    private readonly HttpClient _http;
    private readonly string _jwt;
    private readonly List<string> _entradas = [];
    private ClientWebSocket _socket = new();
    private string _token = string.Empty;
    private int _enviados;

    private Widget(Plataforma plataforma, string jwt)
    {
        _plataforma = plataforma;
        _jwt = jwt;
        _http = Plataforma.Cliente(plataforma.Canales, jwt);
    }

    public byte[] HuellaSesion { get; private set; } = [];

    /// <summary>Identificadores de las entradas recibidas, en orden de llegada.</summary>
    public IReadOnlyList<string> Entradas => _entradas;

    public int Reconexiones { get; private set; }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public static async Task<Widget> AbrirAsync(Plataforma plataforma, string paginaOrigen)
    {
        var widget = new Widget(plataforma, TokensPrueba.ParaServicio("gateway", "ms01-canales"));
        using var abierta = await widget._http.PostAsJsonAsync(
            new Uri("/v1/canales/web/sesiones", UriKind.Relative),
            new { paginaOrigen },
            Cancelacion
        );
        abierta.EnsureSuccessStatusCode();
        widget._token = (await abierta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion))
            .GetProperty("tokenSesion")
            .GetString()!;
        widget._http.DefaultRequestHeaders.Add("X-Token-Sesion", widget._token);
        widget.HuellaSesion = Convert.FromHexString(Huella.De(widget._token));
        await widget.ConectarAsync(Cancelacion);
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

                if (parte.MessageType == WebSocketMessageType.Close)
                {
                    Anotar(parte);
                    if (
                        parte.CloseStatus
                        is not (WebSocketCloseStatus.InternalServerError or WebSocketCloseStatus.EndpointUnavailable)
                    )
                    {
                        throw new InvalidOperationException(
                            $"El servidor cerró con {parte.CloseStatus} esperando «{esperado}». "
                                + $"Llegó: {string.Join(" | ", vistos)}"
                        );
                    }

                    // El mismo ritmo que el sondeo del servidor, para no girar en vacío si sigue fallando.
                    await Task.Delay(500, plazo.Token);
                    await ConectarAsync(plazo.Token);
                    Reconexiones++;
                    continue;
                }

                var recibida = JsonElement.Parse(entrada.ToArray());
                _entradas.Add(recibida.GetProperty("id").GetString()!);
                var mensaje = recibida.GetProperty("mensaje");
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
        catch (Exception ex)
            when (ex is OperationCanceledException or WebSocketException
                && plazo.IsCancellationRequested
                && !Cancelacion.IsCancellationRequested
            )
        {
            throw new TimeoutException(
                $"No llegó «{esperado}» (reconexiones: {Reconexiones}). Llegó: {string.Join(" | ", vistos)}"
                    + UltimosRegistros(_plataforma),
                ex
            );
        }
    }

    public ValueTask DisposeAsync()
    {
        _socket.Dispose();
        _http.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>Saluda con <c>desde</c> = última entrada recibida (nulo la primera vez).</summary>
    private async Task ConectarAsync(CancellationToken cancelacion)
    {
        _socket.Dispose();
        _socket = new();
        _socket.Options.SetRequestHeader("Authorization", "Bearer " + _jwt);
        var destino = new UriBuilder(_http.BaseAddress!) { Scheme = "ws", Path = "/v1/canales/web/conexion" };
        await _socket.ConnectAsync(destino.Uri, cancelacion);
        await _socket.SendAsync(
            JsonSerializer.SerializeToUtf8Bytes(new { tokenSesion = _token, desde = _entradas.LastOrDefault() }),
            WebSocketMessageType.Text,
            true,
            cancelacion
        );
    }

    /// <summary>Una reconexión no puede pasar en silencio: el cierre y lo que registró MS-01 quedan en la salida.</summary>
    private void Anotar(WebSocketReceiveResult cierre)
    {
        var lineas = _plataforma.Registros.Lineas.Where(l =>
            l.Contains("Se cortó la entrega web", StringComparison.Ordinal)
        );
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Cierre del WebSocket: {(int?)cierre.CloseStatus} {cierre.CloseStatus}, motivo "
                + $"«{cierre.CloseStatusDescription}».\n{string.Join('\n', lineas)}"
        );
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
        try
        {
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
                        var texto = c.GetProperty("contenido").GetString()!;
                        if (
                            !entregados.Contains(id)
                            || !texto.Contains(esperado, StringComparison.Ordinal)
                            || !EsDeEsteTelefono(c)
                            || !_leidos.Add(id)
                        )
                        {
                            continue;
                        }

                        recibido = new(
                            texto,
                            [.. c.GetProperty("opciones").EnumerateArray().Select(o => o.GetString()!)]
                        );
                        return true;
                    }

                    return false;
                },
                $"el WhatsApp no recibió «{esperado}»"
            );
        }
        catch (Exception ex) when (!Cancelacion.IsCancellationRequested)
        {
            var llegados = plataforma
                .Broker.Where(e => e.Clave == EnviarMensaje.Clave && EsDeEsteTelefono(e.Cuerpo))
                .Select(e => e.Cuerpo.GetProperty("contenido").GetString())
                .TakeLast(5);
            throw new TimeoutException(
                $"{ex.Message}\nÚltimos textos a ese teléfono: {string.Join(" | ", llegados)}"
                    + UltimosRegistros(plataforma),
                ex
            );
        }

        return recibido!;
    }

    private bool EsDeEsteTelefono(JsonElement comando) =>
        comando.GetProperty("telefonoCifrado").GetString() is { } cifrado
        && plataforma.Cifrador.Descifrar(Convert.FromBase64String(cifrado)) == telefono;
}
