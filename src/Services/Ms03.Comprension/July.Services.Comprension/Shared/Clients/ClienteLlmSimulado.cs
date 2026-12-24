using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using July.Services.Comprension.Features.DetectarIntencion.V1;
using Microsoft.Extensions.AI;

namespace July.Services.Comprension.Shared.Clients;

/// <summary>
/// Sustituto local del proveedor de LLM: reglas fijas, sin red. No es un modelo; el proveedor real
/// (AI Gateway de WSO2) aún no está conectado.
/// </summary>
public sealed partial class ClienteLlmSimulado : IChatClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(messages);
        cancellationToken.ThrowIfCancellationRequested();
        var mensajes = messages.ToList();
        var original = mensajes.Last(m => m.Role == ChatRole.User).Text;
        var texto = TextoProspecto.Normalizar(original);

        // El manejador deja el catálogo en la última línea de las instrucciones.
        var catalogo = mensajes.First(m => m.Role == ChatRole.System).Text.Split('\n')[^1];
        var linea = JsonSerializer
            .Deserialize<List<LineaCatalogo>>(catalogo, Json)!
            .Find(l => TextoProspecto.Menciona(original, l));

        var intencion = texto switch
        {
            _ when texto.Contains("consentimiento", StringComparison.Ordinal)
                    && texto.Contains("retir", StringComparison.Ordinal) => "RETIRAR_CONSENTIMIENTO",
            _ when Asesor().IsMatch(texto) => "HABLAR_CON_ASESOR",
            _ when texto.Contains('?', StringComparison.Ordinal) => "PREGUNTA_FRECUENTE",
            _ when linea is not null || Credito().IsMatch(texto) => "CREDITO",
            _ => "DESCONOCIDA",
        };
        var monto = Monto().Match(texto);
        var plazo = Plazo().Match(texto);
        var destino = Destino().Match(original);
        var respuesta = JsonSerializer.Serialize(
            new
            {
                intencion,
                lineaCodigo = linea?.Codigo,
                monto = monto.Success ? Numero(monto.Value) : (decimal?)null,
                plazo = plazo.Success
                    ? Numero(plazo.Groups[1].Value) * (plazo.Groups[2].Value.StartsWith('a') ? 12 : 1)
                    : null,
                destino = destino.Success ? destino.Groups[1].Value.Trim() : null,
            },
            Json
        );
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, respuesta)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
        // Nada que liberar.
    }

    private static int? Numero(string cifra) =>
        int.TryParse(cifra, CultureInfo.InvariantCulture, out var numero) && numero < 100_000_000 ? numero : null;

    [GeneratedRegex(@"\b(asesor|persona|humano)\b")]
    private static partial Regex Asesor();

    [GeneratedRegex(@"\b(credito|prestamo)\b")]
    private static partial Regex Credito();

    [GeneratedRegex(@"(?<![0-9])[0-9]{3,8}(?![0-9])")]
    private static partial Regex Monto();

    [GeneratedRegex(@"(?<![0-9])([0-9]{1,3})\s*(meses|mes|anos|ano)\b")]
    private static partial Regex Plazo();

    [GeneratedRegex(@"\bpara ([^0-9.,;?\[\]]{3,100})", RegexOptions.IgnoreCase)]
    private static partial Regex Destino();
}
