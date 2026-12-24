using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Canales.Contracts;
using July.Services.Canales.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace July.Services.Canales.TestShared;

public static class Datos
{
    public const string Telefono = "0991234567";
    public const string TelefonoMeta = "593991234567";

    public static readonly Dictionary<string, string?> Llaves = new()
    {
        ["Cifrado:Llaves:1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Cifrado:LlaveIndice"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
    };

    public static CifradorColumna Cifrador() =>
        new(new ProveedorLlavesConfiguracion(new ConfigurationBuilder().AddInMemoryCollection(Llaves).Build()));

    public static Campana Campana(string codigo, bool vigente = true, DateOnly? inicio = null, DateOnly? fin = null) =>
        new()
        {
            Codigo = codigo,
            Nombre = "Campaña ficticia",
            Vigente = vigente,
            Inicio = inicio,
            Fin = fin,
            PublicadoPor = Guid.NewGuid(),
        };
}

public sealed class Reloj : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = new(2026, 12, 24, 15, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Ahora;
}

public sealed class ColaEnMemoria : IColaEntrada
{
    private readonly Lock _candado = new();
    private readonly HashSet<string> _vistos = [];
    private readonly List<EntradaCola> _pendientes = [];

    public IReadOnlyList<EntradaCola> Pendientes
    {
        get
        {
            lock (_candado)
            {
                return [.. _pendientes];
            }
        }
    }

    /// <summary>Simula una entrada que el adaptador no puede leer.</summary>
    public void AgregarIlegible()
    {
        lock (_candado)
        {
            _pendientes.Add(new(Guid.NewGuid().ToString(), null));
        }
    }

    public Task<bool> EncolarAsync(MensajeEnCola mensaje, CancellationToken cancelacion)
    {
        lock (_candado)
        {
            if (!_vistos.Add(mensaje.IdExterno))
            {
                return Task.FromResult(false);
            }

            _pendientes.Add(new(mensaje.IdMensaje.ToString(), mensaje));
            return Task.FromResult(true);
        }
    }

    public Task<IReadOnlyList<EntradaCola>> LeerAsync(int maximo, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<EntradaCola>>([.. Pendientes.Take(maximo)]);

    public Task ConfirmarAsync(IReadOnlyList<string> ids, CancellationToken cancelacion)
    {
        lock (_candado)
        {
            _pendientes.RemoveAll(e => ids.Contains(e.Id));
        }

        return Task.CompletedTask;
    }

    public Task<long> ContarPendientesAsync(CancellationToken cancelacion) => Task.FromResult((long)Pendientes.Count);
}

public sealed class SesionesEnMemoria(TimeProvider reloj) : ISesionesWeb
{
    public Dictionary<string, (SesionWeb Sesion, DateTimeOffset Vence)> Sesiones { get; } = [];

    public Task GuardarAsync(string huella, SesionWeb sesion, TimeSpan vigencia, CancellationToken cancelacion)
    {
        Sesiones[huella] = (sesion, reloj.GetUtcNow() + vigencia);
        return Task.CompletedTask;
    }

    public Task<SesionWeb?> LeerAsync(string huella, CancellationToken cancelacion) =>
        Task.FromResult(Sesiones.TryGetValue(huella, out var s) && s.Vence > reloj.GetUtcNow() ? s.Sesion : null);
}

public sealed class SalidaWebEnMemoria : ISalidaWeb
{
    public ConcurrentQueue<(string Huella, MensajeSalida Mensaje)> Mensajes { get; } = new();

    public Exception? FallaAlLeer { get; set; }

    public Task DejarAsync(string huellaSesion, MensajeSalida mensaje, CancellationToken cancelacion)
    {
        Mensajes.Enqueue((huellaSesion, mensaje));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EntradaSalida>> LeerAsync(
        string huellaSesion,
        string? desde,
        CancellationToken cancelacion
    )
    {
        if (FallaAlLeer is not null)
        {
            return Task.FromException<IReadOnlyList<EntradaSalida>>(FallaAlLeer);
        }

        var despues = int.Parse((desde ?? "0").Split('-')[0], CultureInfo.InvariantCulture);
        return Task.FromResult<IReadOnlyList<EntradaSalida>>([
            .. Mensajes
                .Where(m => m.Huella == huellaSesion)
                .Select((m, i) => new EntradaSalida($"{i + 1}-0", m.Mensaje))
                .Skip(despues),
        ]);
    }
}

public sealed class AvisosEnMemoria(TimeProvider reloj) : IAvisosEspera
{
    private readonly Dictionary<string, DateTimeOffset> _marcas = [];

    public IReadOnlyCollection<string> Remitentes => _marcas.Keys;

    public Task<bool> MarcarAsync(string remitente, TimeSpan vigencia, CancellationToken cancelacion)
    {
        if (_marcas.TryGetValue(remitente, out var vence) && vence > reloj.GetUtcNow())
        {
            return Task.FromResult(false);
        }

        _marcas[remitente] = reloj.GetUtcNow() + vigencia;
        return Task.FromResult(true);
    }
}

public sealed class CanalWhatsappEnMemoria : ICanalWhatsapp
{
    public ConcurrentQueue<(string Telefono, MensajeSalida Mensaje)> Enviados { get; } = new();

    public Exception? Fallo { get; set; }

    public Task EnviarAsync(string telefono, MensajeSalida mensaje, CancellationToken cancelacion)
    {
        if (Fallo is not null)
        {
            throw Fallo;
        }

        Enviados.Enqueue((telefono, mensaje));
        return Task.CompletedTask;
    }
}

public sealed class CampanasEnMemoria : ICampanas
{
    public List<Campana> Campanas { get; } = [];

    public Task<Campana?> BuscarVigenteAsync(string codigo, DateOnly fecha, CancellationToken cancelacion) =>
        Task.FromResult(Campanas.Find(c => c.Codigo == codigo && c.EstaVigente(fecha)));
}

/// <summary>Outbox en memoria: lo publicado cuenta como registrado al guardar.</summary>
public sealed class OutboxEnMemoria : IEventPublisher, IRegistroEntrantes
{
    private readonly List<IntegrationEvent> _sinGuardar = [];

    public List<IntegrationEvent> Eventos { get; } = [];

    public bool FallaAlGuardar { get; set; }

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        _sinGuardar.Add(evento);
        return Task.CompletedTask;
    }

    public Task<bool> YaRegistradoAsync(Guid idMensaje, CancellationToken cancelacion) =>
        Task.FromResult(Eventos.Exists(e => e.Id == idMensaje));

    public Task GuardarAsync(CancellationToken cancelacion)
    {
        if (FallaAlGuardar)
        {
            _sinGuardar.Clear();
            throw new InvalidOperationException("Fallo de prueba al guardar.");
        }

        Eventos.AddRange(_sinGuardar);
        _sinGuardar.Clear();
        return Task.CompletedTask;
    }
}

/// <summary>Recoge todo lo que se registra, incluidas las excepciones.</summary>
public sealed class Registros : ILoggerProvider, ILogger
{
    public ConcurrentQueue<string> Lineas { get; } = new();

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) => Lineas.Enqueue($"{formatter(state, exception)} {exception}");

    public void Dispose() { }
}
