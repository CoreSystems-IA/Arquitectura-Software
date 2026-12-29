using System.Collections.Concurrent;
using July.Panel.Bff.Clients;
using July.Panel.Bff.Shared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Tests.Shared.Api;
using Tests.Shared.Seguridad;

namespace July.Panel.Bff.EndToEndTests;

public sealed record Llamada(string Servicio, string Metodo, string Ruta, string? Autorizacion, string Cuerpo);

/// <summary>Los diez servicios simulados por HTTP: un puerto por cada uno, así se sabe a quién llamó el BFF.</summary>
public sealed class ServiciosSimulados : IAsyncDisposable
{
    private readonly Dictionary<int, string> _puertos = [];
    private WebApplication _app = null!;

    public ConcurrentQueue<Llamada> Llamadas { get; } = new();

    /// <summary>Qué contesta cada petición: estado y JSON.</summary>
    public Func<Llamada, (int Estado, string? Json)> Contestar { get; set; } = _ => (200, "{}");

    public Dictionary<string, string?> Configuracion { get; } = [];

    public async Task IniciarAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            foreach (var _ in Servicios.Todos)
            {
                k.Listen(System.Net.IPAddress.Loopback, 0);
            }
        });
        _app = builder.Build();
        _app.Run(async http =>
        {
            using var lector = new StreamReader(http.Request.Body);
            var llamada = new Llamada(
                _puertos[http.Connection.LocalPort],
                http.Request.Method,
                http.Request.Path.ToUriComponent() + http.Request.QueryString.ToUriComponent(),
                http.Request.Headers.Authorization,
                await lector.ReadToEndAsync()
            );
            Llamadas.Enqueue(llamada);
            var (estado, json) = Contestar(llamada);
            http.Response.StatusCode = estado;
            if (json is not null)
            {
                http.Response.ContentType = "application/json";
                await http.Response.WriteAsync(json);
            }
        });
        await _app.StartAsync();
        var direcciones = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        foreach (var (servicio, direccion) in Servicios.Todos.Zip(direcciones.Addresses))
        {
            _puertos[new Uri(direccion).Port] = servicio;
            Configuracion[$"services:{servicio}:http:0"] = direccion;
        }
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}

/// <summary>Guarda todo lo que el BFF escribe en sus registros.</summary>
public sealed class RegistrosCapturados : ILoggerProvider, ILogger
{
    public ConcurrentQueue<string> Lineas { get; } = new();

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        Lineas.Enqueue(state.ToString() ?? string.Empty);
        return null;
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) => Lineas.Enqueue($"{formatter(state, exception)}{exception}");

    public void Dispose() { }
}

/// <summary>El BFF en Kestrel, con los servicios simulados y sin broker.</summary>
public sealed class PanelEnMemoria : IAsyncDisposable
{
    public const string Audiencia = "bff-panel";

    public ServiciosSimulados Servicios { get; } = new();

    public RegistrosCapturados Registros { get; } = new();

    public ApiEnMemoria Api { get; private set; } = null!;

    public static async Task<PanelEnMemoria> IniciarAsync()
    {
        var panel = new PanelEnMemoria();
        await panel.Servicios.IniciarAsync();
        panel.Api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(panel.Servicios.Configuracion);
                builder.Logging.AddProvider(panel.Registros);
                builder.AddServiceDefaults();
                builder.AddPanel();
            },
            app =>
            {
                app.MapPanelEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        return panel;
    }

    public static string Token(RolColaborador rol, Guid? sujeto = null, string? agencia = null) =>
        TokensPrueba.Para(rol, Audiencia, agencia, sujeto?.ToString());

    public async ValueTask DisposeAsync()
    {
        await Api.DisposeAsync();
        await Servicios.DisposeAsync();
    }
}
