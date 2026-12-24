using System.Net.WebSockets;
using System.Text.Json;
using July.BuildingBlocks.Core.Results;
using July.Services.Canales.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace July.Services.Canales.Features.EntregarWeb.V1;

/// <summary>Primer mensaje del cliente. El token no viaja en la URL ni en un subprotocolo: quedaría en registros.</summary>
public sealed record SaludoWeb(string? TokenSesion, string? Desde);

/// <summary>Entrega al widget lo que July le responde (CU-08 flujo 1, pasos 11 y 12). Solo sale: se entra por POST.</summary>
public static partial class EntregarWebEndpoint
{
    public const int LargoSaludo = 4096;

    private static readonly TimeSpan PlazoSaludo = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PlazoCierre = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PlazoEnvio = TimeSpan.FromSeconds(10);

    // shortcut: sondeo, el cliente de Redis no admite XREAD bloqueante; pasar a avisos (pub/sub) si pesa.
    private static readonly TimeSpan Sondeo = TimeSpan.FromMilliseconds(500);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IEndpointConventionBuilder MapEntregarWeb(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet("/v1/canales/web/conexion", async (HttpContext http) =>
        {
            if (!http.WebSockets.IsWebSocketRequest)
            {
                await ResultadosHttp
                    .Problema(Error.Validacion("MS01.VALIDACION", "Se esperaba un WebSocket."))
                    .ExecuteAsync(http)
                    .ConfigureAwait(false);
                return;
            }

            using var socket = await http.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
            await AtenderAsync(socket, http.RequestServices, http.RequestAborted).ConfigureAwait(false);
        });

    private static async Task AtenderAsync(WebSocket socket, IServiceProvider servicios, CancellationToken abortada)
    {
        var parada = servicios.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        using var fin = CancellationTokenSource.CreateLinkedTokenSource(abortada, parada);
        var sesiones = servicios.GetRequiredService<ISesionesWeb>();
        var salida = servicios.GetRequiredService<ISalidaWeb>();
        var bufer = new byte[LargoSaludo];

        // Cancelar una lectura aborta el socket sin código de cierre: se espera aparte.
        var lectura = LeerSaludoAsync(socket, bufer);
        Task pendiente = lectura;
        try
        {
            var saludo = await lectura.WaitAsync(PlazoSaludo, fin.Token).ConfigureAwait(false);
            if (saludo is not { TokenSesion.Length: > 0 } || !EsPosicion(saludo.Desde))
            {
                await CerrarAsync(socket, WebSocketCloseStatus.PolicyViolation, lectura).ConfigureAwait(false);
                return;
            }

            var huella = Huella.De(saludo.TokenSesion);
            var desde = saludo.Desde;
            var siguiente = socket.ReceiveAsync(bufer.AsMemory(), CancellationToken.None).AsTask();
            pendiente = siguiente;
            while (!siguiente.IsCompleted)
            {
                if (await sesiones.LeerAsync(huella, fin.Token).ConfigureAwait(false) is null)
                {
                    await CerrarAsync(socket, WebSocketCloseStatus.PolicyViolation, siguiente).ConfigureAwait(false);
                    return;
                }

                foreach (var entrada in await salida.LeerAsync(huella, desde, fin.Token).ConfigureAwait(false))
                {
                    using var envio = CancellationTokenSource.CreateLinkedTokenSource(fin.Token);
                    envio.CancelAfter(PlazoEnvio);
                    await socket
                        .SendAsync(
                            JsonSerializer.SerializeToUtf8Bytes(entrada, Json),
                            WebSocketMessageType.Text,
                            endOfMessage: true,
                            envio.Token
                        )
                        .ConfigureAwait(false);
                    desde = entrada.Id;
                }

                await Task.WhenAny(siguiente, Task.Delay(Sondeo, fin.Token)).ConfigureAwait(false);
                fin.Token.ThrowIfCancellationRequested();
            }

            // O se va el cliente, o manda algo más por un canal que es solo de salida.
            var recibido = await siguiente.ConfigureAwait(false);
            await CerrarAsync(
                    socket,
                    recibido.MessageType == WebSocketMessageType.Close
                        ? WebSocketCloseStatus.NormalClosure
                        : WebSocketCloseStatus.PolicyViolation,
                    siguiente
                )
                .ConfigureAwait(false);
        }
        catch (TimeoutException) when (!lectura.IsCompleted)
        {
            // Solo el plazo del saludo: el tiempo agotado de Redis también es un TimeoutException.
            await CerrarAsync(socket, WebSocketCloseStatus.PolicyViolation, lectura).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (parada.IsCancellationRequested)
        {
            await CerrarAsync(socket, WebSocketCloseStatus.EndpointUnavailable, pendiente).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            // El cliente se fue sin cerrar.
        }
        catch (Exception ex)
        {
            // El cliente reconecta con «desde». Solo el tipo: el mensaje puede llevar datos.
            Fallo(
                servicios.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(EntregarWebEndpoint)),
                ex.GetType().Name
            );
            await CerrarAsync(socket, WebSocketCloseStatus.InternalServerError, pendiente).ConfigureAwait(false);
        }
    }

    /// <summary><c>null</c> si no es un único mensaje de texto JSON dentro del límite.</summary>
    private static async Task<SaludoWeb?> LeerSaludoAsync(WebSocket socket, byte[] bufer)
    {
        var leidos = 0;
        ValueWebSocketReceiveResult parte;
        do
        {
            if (leidos == bufer.Length)
            {
                return null;
            }

            parte = await socket.ReceiveAsync(bufer.AsMemory(leidos), CancellationToken.None).ConfigureAwait(false);
            if (parte.MessageType != WebSocketMessageType.Text)
            {
                return null;
            }

            leidos += parte.Count;
        } while (!parte.EndOfMessage);

        try
        {
            return JsonSerializer.Deserialize<SaludoWeb>(bufer.AsSpan(0, leidos), Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Identificador de entrada de Redis: <c>ms</c> o <c>ms-secuencia</c>.</summary>
    private static bool EsPosicion(string? desde) =>
        desde is null
        || (desde.Split('-') is { Length: <= 2 } partes && partes.All(p => ulong.TryParse(p, out _) && p.Length < 20));

    /// <summary>Envía el cierre y da un momento a que el cliente conteste; si no, corta.</summary>
    private static async Task CerrarAsync(WebSocket socket, WebSocketCloseStatus codigo, Task pendiente)
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var plazo = new CancellationTokenSource(PlazoCierre);
                await socket.CloseOutputAsync(codigo, null, plazo.Token).ConfigureAwait(false);
            }

            await pendiente.WaitAsync(PlazoCierre).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or TimeoutException)
        {
            socket.Abort();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Se cortó la entrega web ({Tipo}).")]
    private static partial void Fallo(ILogger registro, string tipo);
}
