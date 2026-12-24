using System.Collections.Concurrent;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Comprension.Features.DetectarIntencion.V1;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace July.Services.Comprension.TestShared;

public static class Datos
{
    public static LineaCatalogo Micro { get; } = new("MICRO", "Microcrédito", ["negocio", "capital de trabajo"]);

    public static LineaCatalogo Vivienda { get; } = new("VIVIENDA", "Crédito de vivienda", ["casa"]);

    public static string Respuesta(
        string intencion = "CREDITO",
        string? linea = "MICRO",
        string monto = "null",
        string plazo = "null",
        string? destino = null
    )
    {
        var json = $$"""
            {"intencion":"{{intencion}}","lineaCodigo":{{Json(
                linea
            )}},"monto":{{monto}},"plazo":{{plazo}},"destino":{{Json(destino)}}}
            """;
        return json;
    }

    private static string Json(string? valor) => valor is null ? "null" : $"\"{valor}\"";
}

public sealed class LlmFalso : IChatClient
{
    public Func<CancellationToken, Task<string>> Responder { get; set; } = _ => Task.FromResult(Datos.Respuesta());

    public List<ChatMessage> Mensajes { get; } = [];

    public ChatOptions? Opciones { get; private set; }

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        Mensajes.AddRange(messages);
        Opciones = options;
        var texto = await Responder(cancellationToken).ConfigureAwait(false);
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, texto));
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
}

public sealed class CatalogoEnMemoria : ICatalogoLineas
{
    public Func<CancellationToken, Task<IReadOnlyList<LineaCatalogo>>> Responder { get; set; } =
        _ => Task.FromResult<IReadOnlyList<LineaCatalogo>>([Datos.Micro, Datos.Vivienda]);

    public Task<IReadOnlyList<LineaCatalogo>> VigentesAsync(CancellationToken cancelacion) => Responder(cancelacion);
}

public sealed class PublicadorEnMemoria : IEventPublisher
{
    public List<IntegrationEvent> Eventos { get; } = [];

    public Exception? Fallo { get; set; }

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();
        if (Fallo is not null)
        {
            return Task.FromException(Fallo);
        }

        Eventos.Add(evento);
        return Task.CompletedTask;
    }
}

/// <summary>Recoge todo lo que se registra, con la excepción incluida.</summary>
public sealed class RegistroEnMemoria<T> : ILogger<T>
{
    public ConcurrentQueue<string> Mensajes { get; } = new();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) => Mensajes.Enqueue($"{formatter(state, exception)} {exception}");
}
