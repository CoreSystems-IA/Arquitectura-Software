using System.Reflection;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Precalificacion;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.TestShared;

public static class Datos
{
    public static readonly IdentidadProspecto Identidad = new(
        "Ana Prueba",
        "0100000009",
        "ana@prueba.ec",
        "0990000001"
    );

    public static SolicitudCredito Solicitud(string linea = "MICRO", Guid? id = null, Guid? lead = null) =>
        SolicitudCredito.Iniciar(
            id ?? Guid.NewGuid(),
            lead ?? Guid.NewGuid(),
            Guid.NewGuid(),
            linea,
            DateTimeOffset.UtcNow
        );

    /// <summary>Con los cinco datos propios: solo falta confirmarla.</summary>
    public static async Task<SolicitudCredito> CompletaAsync(string linea = "MICRO")
    {
        var solicitud = Solicitud(linea);
        foreach (
            var (campo, valor) in new[]
            {
                (CampoSolicitud.Monto, "5000"),
                (CampoSolicitud.Plazo, "24"),
                (CampoSolicitud.Destino, "Capital de trabajo"),
                (CampoSolicitud.IngresosMensuales, "1400"),
                (CampoSolicitud.ActividadEconomica, "Tienda de abarrotes"),
            }
        )
        {
            if (
                await solicitud.RegistrarDatoAsync(campo, valor, (_, _) => Task.FromResult<string?>(null)) is { } motivo
            )
            {
                throw new InvalidOperationException(motivo);
            }
        }

        return solicitud;
    }

    /// <summary>Confirmada, con escenario elegido y el resultado de MS-09.</summary>
    public static async Task<SolicitudCredito> PrecalificadaAsync(
        ResultadoPrecalificacion resultado = ResultadoPrecalificacion.Apto
    )
    {
        var solicitud = await CompletaAsync();
        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
        var simulacion = Guid.NewGuid();
        solicitud.Elegir(simulacion, DateTimeOffset.UtcNow);
        solicitud.RegistrarPrecalificacion(
            new PrecalificacionEmitida(solicitud.IdLead, solicitud.IdSolicitud, resultado, "v1")
            {
                IdSimulacion = simulacion,
                IdRegla = Guid.NewGuid(),
                CapacidadPago = 210m,
                Factores = [],
            }
        );
        return solicitud;
    }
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

/// <summary>Entrega copias, como la base: lo que no se guarda se pierde.</summary>
public sealed class RepositorioEnMemoria(PublicadorEnMemoria publicador) : ISolicitudRepositorio
{
    private static readonly MethodInfo Clonar = typeof(object).GetMethod(
        "MemberwiseClone",
        BindingFlags.Instance | BindingFlags.NonPublic
    )!;

    private readonly List<SolicitudCredito> _leidas = [];

    public Dictionary<Guid, SolicitudCredito> Filas { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado; antes hace lo que habría hecho la otra petición.</summary>
    public Queue<Action> Choques { get; } = new();

    public void Sembrar(SolicitudCredito solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        Filas[solicitud.IdSolicitud] = Copia(solicitud);
    }

    public Task<SolicitudCredito?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Task.FromResult(Leer(Filas.GetValueOrDefault(idSolicitud)));

    public Task<SolicitudCredito?> BuscarPorLeadAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Leer(Filas.Values.SingleOrDefault(s => s.IdLead == idLead)));

    public Dictionary<Guid, AsesorLead> Asesores { get; } = [];

    public Task<IReadOnlyList<SolicitudCredito>> PorEstadoAsync(
        IReadOnlyCollection<EstadoSolicitud> estados,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<SolicitudCredito>>([
            .. Filas.Values.Where(s => estados.Contains(s.Estado)).OrderByDescending(s => s.CreadaEn).Take(maximo),
        ]);

    public Task<IReadOnlyList<SolicitudCredito>> DeAsesorAsync(
        Guid idAsesor,
        EstadoSolicitud? estado,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<SolicitudCredito>>([
            .. Filas
                .Values.Where(s => Asesores.GetValueOrDefault(s.IdLead)?.IdAsesor == idAsesor)
                .Where(s => estado is null || s.Estado == estado)
                .OrderByDescending(s => s.CreadaEn)
                .Take(maximo),
        ]);

    public Task<AsesorLead?> AsesorDeAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Asesores.GetValueOrDefault(idLead));

    public void Agregar(SolicitudCredito solicitud) => _leidas.Add(solicitud);

    public void Agregar(AsesorLead asesor) => Asesores[asesor.IdLead] = asesor;

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = !Choques.TryDequeue(out var choque);
        if (guarda)
        {
            _leidas.ForEach(Sembrar);
            publicador.Eventos.AddRange(publicador.Pendientes);
        }

        _leidas.Clear();
        publicador.Pendientes.Clear();
        choque?.Invoke();
        return Task.FromResult(guarda);
    }

    private static readonly FieldInfo Documentos = typeof(SolicitudCredito).GetField(
        "_documentos",
        BindingFlags.Instance | BindingFlags.NonPublic
    )!;

    private static SolicitudCredito Copia(SolicitudCredito s)
    {
        var copia = (SolicitudCredito)Clonar.Invoke(s, null)!;
        Documentos.SetValue(copia, new List<SolicitudDocumento>((List<SolicitudDocumento>)Documentos.GetValue(s)!));
        return copia;
    }

    private SolicitudCredito? Leer(SolicitudCredito? fila)
    {
        if (fila is null)
        {
            return null;
        }

        var copia = Copia(fila);
        _leidas.Add(copia);
        return copia;
    }
}

public sealed class ProspectosFalso : IProspectos
{
    public IdentidadProspecto Identidad { get; set; } = Datos.Identidad;

    public bool Caido { get; set; }

    public int Llamadas { get; private set; }

    public Task<IdentidadProspecto> IdentidadAsync(Guid idProspecto, CancellationToken cancelacion)
    {
        Llamadas++;
        return Caido
            ? throw new DependenciaNoDisponibleException(Error.NoDisponible("MS06.PROSPECTOS_NO_DISPONIBLE", "Caído."))
            : Task.FromResult(Identidad);
    }
}

public sealed class SimulacionesFalso : ISimulaciones
{
    public Dictionary<Guid, SimulacionLeida> Filas { get; } = [];

    public bool Caido { get; set; }

    public int Llamadas { get; private set; }

    public Task<SimulacionLeida?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion)
    {
        Llamadas++;
        var error = Error.NoDisponible("MS06.SIMULACIONES_NO_DISPONIBLE", "Caído.");
        return Caido
            ? throw new DependenciaNoDisponibleException(error)
            : Task.FromResult(Filas.GetValueOrDefault(idSimulacion));
    }
}

/// <summary>MICRO: 500 a 20000 a 6, 12 o 24 meses. VIVIENDA: desde 10000 a 120 meses.</summary>
public sealed class CatalogoFalso : ICatalogoLineas
{
    public Dictionary<string, (string Nombre, decimal Minimo, decimal Maximo, int[] Plazos)> Lineas { get; } =
        new()
        {
            ["MICRO"] = ("Microcrédito", 500, 20000, [6, 12, 24]),
            ["VIVIENDA"] = ("Vivienda", 10000, 90000, [120]),
        };

    public bool Caido { get; set; }

    public List<(string Codigo, decimal Monto, int? Plazo)> Consultas { get; } = [];

    public Task<LineaVigente?> ObtenerAsync(string codigo, CancellationToken cancelacion)
    {
        Exigir();
        return Task.FromResult(Lineas.TryGetValue(codigo, out var l) ? new LineaVigente(l.Nombre, l.Minimo) : null);
    }

    public Task<Condiciones?> CondicionesAsync(string codigo, decimal monto, int? plazo, CancellationToken cancelacion)
    {
        Exigir();
        Consultas.Add((codigo, monto, plazo));
        if (!Lineas.TryGetValue(codigo, out var l))
        {
            return Task.FromResult<Condiciones?>(null);
        }

        string? motivo = null;
        if (monto < l.Minimo || monto > l.Maximo)
        {
            motivo = $"Monto fuera de {l.Nombre}.";
        }
        else if (plazo is { } p && !l.Plazos.Contains(p))
        {
            motivo = $"Plazo fuera de {l.Nombre}.";
        }

        return Task.FromResult<Condiciones?>(new(motivo));
    }

    private void Exigir()
    {
        if (Caido)
        {
            throw new DependenciaNoDisponibleException(Error.NoDisponible("MS06.CATALOGO_NO_DISPONIBLE", "Caído."));
        }
    }
}
