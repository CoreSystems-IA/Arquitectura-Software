using July.BuildingBlocks.Core.Messaging;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Features.PublicarLinea.V1;
using July.Services.Catalogo.Models;

namespace July.Services.Catalogo.TestShared;

public static class Datos
{
    public static readonly Guid Productos = new("aaaaaaaa-0000-0000-0000-000000000001");

    public static DatosLinea Linea(string nombre = "Microcrédito") =>
        new(nombre, 500, 20000, [18, 6, 12], ["negocio", "capital"], ["Cédula", "RUC"], ["Apertura de cuenta"], 0, 0);

    public static PublicarLineaPeticion Peticion(string codigo = "MICRO", Guid? id = null)
    {
        var d = Linea();
        return new(
            id ?? Guid.NewGuid(),
            codigo,
            d.Nombre,
            d.MontoMinimo,
            d.MontoMaximo,
            d.Plazos,
            d.PalabrasClave,
            d.Requisitos,
            d.RequisitosAfiliacion,
            null,
            null
        );
    }

    public static LineaCredito Version(string codigo = "MICRO", decimal tasa = 0.16m) =>
        LineaCredito.Publicar(Guid.NewGuid(), codigo, "v1", tasa, Linea(), Productos, DateTimeOffset.UtcNow);
}

public sealed class PublicadorEnMemoria : IEventPublisher
{
    public List<IntegrationEvent> Eventos { get; } = [];

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        Eventos.Add(evento);
        return Task.CompletedTask;
    }
}

public sealed class RepositorioEnMemoria : ILineaRepositorio
{
    private readonly List<LineaCredito> _pendientes = [];

    public List<LineaCredito> Versiones { get; } = [];

    public List<Linea> Lineas { get; } = [];

    public List<LineaTasa> Tasas { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado; antes hace lo que habría hecho la otra petición.</summary>
    public Queue<Action> Choques { get; } = new();

    public int Guardados { get; private set; }

    public RepositorioEnMemoria ConTasa(string clave, decimal tasa)
    {
        Tasas.Add(LineaTasa.Registrar(clave, tasa, Datos.Productos, DateTimeOffset.UtcNow.AddMinutes(-1)));
        return this;
    }

    public void Sembrar(LineaCredito version)
    {
        ArgumentNullException.ThrowIfNull(version);
        if (!Lineas.Exists(l => l.Codigo == version.Codigo))
        {
            Lineas.Add(new(version.Codigo));
        }

        Versiones.Add(version);
    }

    public Task<IReadOnlyList<LineaCredito>> VigentesAsync(CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<LineaCredito>>([
            .. Versiones.Where(v => v.Vigente).OrderBy(v => v.Codigo, StringComparer.Ordinal),
        ]);

    public Task<LineaCredito?> BuscarVigenteAsync(string codigo, CancellationToken cancelacion) =>
        Task.FromResult(Versiones.SingleOrDefault(v => v.Codigo == codigo && v.Vigente));

    public Task<LineaCredito?> ObtenerVersionAsync(Guid idLineaVersion, CancellationToken cancelacion) =>
        Task.FromResult(Versiones.Find(v => v.IdLineaVersion == idLineaVersion));

    public Task<IReadOnlyList<string>> CodigosAsync(CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<string>>([.. Lineas.Select(l => l.Codigo)]);

    public Task<int> ContarVersionesAsync(string codigo, CancellationToken cancelacion) =>
        Task.FromResult(Versiones.Count(v => v.Codigo == codigo));

    public Task<LineaTasa?> TasaAsync(string clave, CancellationToken cancelacion) =>
        Task.FromResult(Tasas.Find(t => t.Clave == clave));

    public void Agregar(LineaCredito version) => _pendientes.Add(version);

    public void Agregar(Linea linea) => Lineas.Add(linea);

    public void Agregar(LineaTasa tasa) => Tasas.Add(tasa);

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        if (Choques.TryDequeue(out var choque))
        {
            _pendientes.Clear();
            choque();
            return Task.FromResult(false);
        }

        Confirmar();
        Guardados++;
        return Task.FromResult(true);
    }

    /// <summary>Lo que hace el consumidor al guardar lo que dejó el manejador.</summary>
    public void Confirmar()
    {
        _pendientes.ForEach(Sembrar);
        _pendientes.Clear();
    }
}
