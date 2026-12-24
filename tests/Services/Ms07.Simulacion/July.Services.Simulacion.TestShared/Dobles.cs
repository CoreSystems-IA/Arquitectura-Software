using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Models;
using July.Services.Simulaciones.ValueObjects;

namespace July.Services.Simulaciones.TestShared;

public static class Datos
{
    /// <summary>MICRO al 16 %: 500 a 20000 a 6, 12, 24 o 36 meses; seguro 0,05 % mensual y 10 de cargos.</summary>
    public static LineaVigente Linea(
        decimal tasa = 0.16m,
        string version = "v1",
        decimal seguro = 0.0005m,
        decimal cargos = 10m
    ) => new("MICRO", Guid.NewGuid(), version, tasa, [6, 12, 24, 36], 500, 20000, seguro, cargos);

    public static Simulacion Simulacion(
        decimal monto = 5000,
        int plazo = 24,
        Guid? id = null,
        Guid? solicitud = null,
        LineaVigente? linea = null,
        OrigenSimulacion origen = OrigenSimulacion.Solicitada
    ) =>
        Models.Simulacion.Calcular(
            id ?? Guid.NewGuid(),
            solicitud ?? Guid.NewGuid(),
            linea ?? Linea(),
            monto,
            plazo,
            origen,
            DateTimeOffset.UtcNow
        );
}

public sealed class PublicadorEnMemoria : IEventPublisher
{
    public List<IntegrationEvent> Pendientes { get; } = [];

    /// <summary>Solo los que se guardaron.</summary>
    public List<IntegrationEvent> Eventos { get; } = [];

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        Pendientes.Add(evento);
        return Task.CompletedTask;
    }
}

public sealed class RepositorioEnMemoria(PublicadorEnMemoria publicador) : ISimulacionRepositorio
{
    private readonly List<Simulacion> _nuevas = [];

    public Dictionary<Guid, Simulacion> Filas { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado; antes hace lo que habría hecho la otra petición.</summary>
    public Queue<Action> Choques { get; } = new();

    public void Sembrar(Simulacion simulacion)
    {
        ArgumentNullException.ThrowIfNull(simulacion);
        Filas[simulacion.IdSimulacion] = simulacion;
    }

    public Task<Simulacion?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion) =>
        Task.FromResult(Filas.GetValueOrDefault(idSimulacion));

    public Task<IReadOnlyList<Simulacion>> DeSolicitudAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Simulacion>>([
            .. Filas.Values.Where(s => s.IdSolicitud == idSolicitud).OrderBy(s => s.CalculadaEn),
        ]);

    public void Agregar(Simulacion simulacion) => _nuevas.Add(simulacion);

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = !Choques.TryDequeue(out var choque);
        if (guarda)
        {
            _nuevas.ForEach(Sembrar);
            publicador.Eventos.AddRange(publicador.Pendientes);
        }

        _nuevas.Clear();
        publicador.Pendientes.Clear();
        choque?.Invoke();
        return Task.FromResult(guarda);
    }
}

public sealed class CatalogoFalso : ICatalogoLineas
{
    /// <summary>La versión vigente; <c>null</c> si la línea dejó de estarlo.</summary>
    public LineaVigente? Linea { get; set; } = Datos.Linea();

    public bool Caido { get; set; }

    public int Llamadas { get; private set; }

    public Task<LineaVigente?> ObtenerAsync(string codigo, CancellationToken cancelacion)
    {
        Llamadas++;
        return Caido
            ? throw new DependenciaNoDisponibleException(Error.NoDisponible("MS07.CATALOGO_NO_DISPONIBLE", "Caído."))
            : Task.FromResult(Linea?.Codigo == codigo ? Linea : null);
    }

    public async Task<Condiciones?> CondicionesAsync(
        string codigo,
        decimal monto,
        int plazo,
        CancellationToken cancelacion
    )
    {
        var linea = await ObtenerAsync(codigo, cancelacion).ConfigureAwait(false);
        if (linea is null)
        {
            return null;
        }

        var vale = monto >= linea.MontoMinimo && monto <= linea.MontoMaximo && linea.Plazos.Contains(plazo);
        return new(vale ? null : "Fuera de rango: de 500 a 20000 dólares, a 6, 12, 24 y 36 meses.", linea);
    }
}
