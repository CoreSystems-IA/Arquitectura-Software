using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Precalificaciones.TestShared;

public static class Datos
{
    public static readonly Guid Comite = new("99999999-9999-9999-9999-999999999999");

    /// <summary>15 % de los ingresos, de 18 a 75 años y revisión desde el 90 % de la capacidad.</summary>
    public static ReglaNegocio Regla(
        decimal porcentaje = 0.15m,
        decimal umbral = 0.9m,
        string version = "v1",
        Guid? id = null
    ) =>
        ReglaNegocio.Publicar(id ?? Guid.NewGuid(), version, porcentaje, 18, 75, umbral, Comite, DateTimeOffset.UtcNow);

    /// <summary>Con 1400 de ingresos y la regla por defecto, la capacidad es 210 y el umbral 189.</summary>
    public static Models.SolicitudCredito Solicitud(
        decimal cuota = 180,
        decimal ingresos = 1400,
        int? edad = 35,
        CondicionSocio condicion = CondicionSocio.Socio,
        Guid? id = null,
        Guid? simulacion = null
    ) => new(id ?? Guid.NewGuid(), simulacion ?? Guid.NewGuid(), ingresos, cuota, edad, condicion);
}

/// <summary>Publica como el outbox: un identificador repetido no entra dos veces.</summary>
public sealed class OutboxEnMemoria : IEventPublisher, IEmisiones
{
    private readonly List<IntegrationEvent> _pendientes = [];

    public List<IntegrationEvent> Eventos { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado; antes hace lo que habría hecho la otra petición.</summary>
    public Queue<Action> Choques { get; } = new();

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        _pendientes.Add(evento);
        return Task.CompletedTask;
    }

    public Task<bool> EmitidoAsync(Guid idEvento, CancellationToken cancelacion) =>
        Task.FromResult(Eventos.Exists(e => e.Id == idEvento));

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = !Choques.TryDequeue(out var choque);
        if (guarda)
        {
            if (_pendientes.Exists(p => Eventos.Exists(e => e.Id == p.Id)))
            {
                throw new InvalidOperationException("Se volvió a publicar un evento ya emitido.");
            }

            Eventos.AddRange(_pendientes);
        }

        _pendientes.Clear();
        choque?.Invoke();
        return Task.FromResult(guarda);
    }
}

public sealed class ReglasEnMemoria : IReglaRepositorio
{
    private readonly List<ReglaNegocio> _nuevas = [];

    public List<ReglaNegocio> Filas { get; } = [];

    public Queue<Action> Choques { get; } = new();

    public Task<ReglaNegocio?> VigenteAsync(CancellationToken cancelacion) =>
        Task.FromResult(Filas.SingleOrDefault(r => r.Vigente));

    public Task<ReglaNegocio?> ObtenerAsync(Guid idRegla, CancellationToken cancelacion) =>
        Task.FromResult(Filas.SingleOrDefault(r => r.IdRegla == idRegla));

    public Task<int> ContarAsync(CancellationToken cancelacion) => Task.FromResult(Filas.Count);

    public void Agregar(ReglaNegocio regla) => _nuevas.Add(regla);

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = !Choques.TryDequeue(out var choque);
        if (guarda)
        {
            Filas.AddRange(_nuevas);
        }

        _nuevas.Clear();
        choque?.Invoke();
        return Task.FromResult(guarda);
    }
}

/// <summary>MS-06, MS-07 y MS-04 con una solicitud confirmada, su simulación elegida y su prospecto.</summary>
public sealed class FuentesFalsas : ISolicitudes, ISimulaciones, IProspectos
{
    public Guid IdSolicitud { get; init; } = Guid.NewGuid();

    public Guid IdSimulacion { get; init; } = Guid.NewGuid();

    public Guid IdLead { get; init; } = Guid.NewGuid();

    public Guid IdProspecto { get; init; } = Guid.NewGuid();

    public SolicitudLeida? Solicitud { get; set; }

    public SimulacionLeida? Simulacion { get; set; }

    public ProspectoLeido? Prospecto { get; set; } = new(35, CondicionSocio.Socio);

    /// <summary>El nombre del puerto que no responde.</summary>
    public string? Caido { get; set; }

    public static FuentesFalsas Confirmada(decimal cuota = 180, decimal ingresos = 1400, Guid? solicitud = null)
    {
        var f = new FuentesFalsas { IdSolicitud = solicitud ?? Guid.NewGuid() };
        f.Solicitud = new(
            f.IdLead,
            f.IdProspecto,
            "MICRO",
            EstadoSolicitud.Confirmada,
            ingresos,
            f.IdSimulacion,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero)
        );
        f.Simulacion = new(f.IdSolicitud, "MICRO", cuota);
        return f;
    }

    Task<SolicitudLeida?> ISolicitudes.ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Responder("MS06", idSolicitud == IdSolicitud ? Solicitud : null);

    Task<SimulacionLeida?> ISimulaciones.ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion) =>
        Responder("MS07", idSimulacion == IdSimulacion ? Simulacion : null);

    Task<ProspectoLeido?> IProspectos.ObtenerAsync(Guid idProspecto, CancellationToken cancelacion) =>
        Responder("MS04", idProspecto == IdProspecto ? Prospecto : null);

    private Task<T?> Responder<T>(string puerto, T? valor)
        where T : class =>
        Caido == puerto
            ? throw new DependenciaNoDisponibleException(Error.NoDisponible($"MS09.{puerto}_NO_DISPONIBLE", "Caído."))
            : Task.FromResult(valor);
}
