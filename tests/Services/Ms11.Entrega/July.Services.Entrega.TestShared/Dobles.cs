using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;

namespace July.Services.Entrega.TestShared;

public static class Datos
{
    public const string Nombres = "Rosa Ficticia Prueba";
    public const string Cedula = "1100000007";
    public const string Telefono = "0990000007";
    public const string Correo = "rosa.ficticia@prueba.test";
    public const string Necesidad = "Capital para mi tienda";

    /// <summary>Los que no pueden salir en eventos, avisos ni registros.</summary>
    public static readonly string[] Personales = [Nombres, Cedula, Telefono, Correo, Necesidad];

    public static readonly Guid Jefe = new("88888888-8888-8888-8888-888888888888");

    public static readonly DateTimeOffset Ahora = new(2027, 1, 4, 15, 0, 0, TimeSpan.Zero);

    public static Dictionary<string, string> Criterios(
        string caliente = "APTO+CITA",
        string tibio = "APTO,A_REVISAR",
        string reactivaciones = "2"
    ) =>
        new()
        {
            ["caliente"] = caliente,
            ["tibio"] = tibio,
            ["maxReactivaciones"] = reactivaciones,
        };

    public static Models.ReglaNegocio Regla(Guid? id = null, string version = "v1") =>
        Models.ReglaNegocio.Publicar(id ?? Guid.NewGuid(), version, Criterios(), Jefe, Ahora);

    public static LeadPrecalificado Precalificado(
        Guid? lead = null,
        ResultadoPrecalificacion resultado = ResultadoPrecalificacion.Apto,
        DateTimeOffset? en = null,
        Guid? prospecto = null,
        Guid? solicitud = null,
        Guid? simulacion = null
    ) =>
        new(lead ?? Guid.NewGuid(), prospecto ?? Guid.NewGuid(), Guid.NewGuid(), "MICRO", resultado)
        {
            OcurridoEn = en ?? Ahora,
            IdSolicitud = solicitud ?? Guid.NewGuid(),
            IdSimulacion = simulacion ?? Guid.NewGuid(),
            CapacidadPago = 210m,
            ResultadoCondicionado = false,
            Factores = ["Ya eres socio de la cooperativa."],
            VersionReglas = "v1",
        };
}

public sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = ahora;

    public override DateTimeOffset GetUtcNow() => Ahora;
}

/// <summary>Las fichas y, como el outbox, los eventos que se guardan con ellas.</summary>
public sealed class FichasEnMemoria : IFichaRepositorio, IEventPublisher
{
    private readonly List<IntegrationEvent> _pendientes = [];

    public List<FichaLead> Filas { get; } = [];

    public List<IntegrationEvent> Eventos { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado.</summary>
    public int Choques { get; set; }

    public Task<FichaLead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Filas.Find(f => f.IdLead == idLead));

    public Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Filas
                .Where(f => f.Pendiente(ahora))
                .OrderBy(f => f.ProximoIntento)
                .Select(f => f.IdLead)
                .Take(maximo)
                .ToList()
        );

    public void Agregar(FichaLead ficha) => Filas.Add(ficha);

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        _pendientes.Add(evento);
        return Task.CompletedTask;
    }

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = Choques == 0;
        if (guarda)
        {
            Eventos.AddRange(_pendientes);
        }
        else
        {
            Choques--;
        }

        _pendientes.Clear();
        return Task.FromResult(guarda);
    }
}

public sealed class ReglasEnMemoria : IReglaRepositorio
{
    private readonly List<Models.ReglaNegocio> _nuevas = [];

    public List<Models.ReglaNegocio> Filas { get; } = [];

    public int Choques { get; set; }

    public Task<Models.ReglaNegocio?> VigenteAsync(CancellationToken cancelacion) =>
        Task.FromResult(Filas.SingleOrDefault(r => r.Vigente));

    public Task<Models.ReglaNegocio?> ObtenerAsync(Guid idRegla, CancellationToken cancelacion) =>
        Task.FromResult(Filas.Find(r => r.IdRegla == idRegla));

    public Task<int> ContarAsync(CancellationToken cancelacion) => Task.FromResult(Filas.Count);

    public void Agregar(Models.ReglaNegocio regla) => _nuevas.Add(regla);

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = Choques == 0;
        if (guarda)
        {
            Filas.AddRange(_nuevas);
        }
        else
        {
            Choques--;
        }

        _nuevas.Clear();
        return Task.FromResult(guarda);
    }
}

/// <summary>MS-04, MS-05, MS-06 y MS-07 con un prospecto ficticio y consentimiento.</summary>
public sealed class FuentesFalsas : IProspectos, ILeads, ISolicitudes, ISimulaciones
{
    public bool Consentimiento { get; set; } = true;

    public CondicionSocio Condicion { get; set; } = CondicionSocio.Socio;

    public string? Correo { get; set; } = Datos.Correo;

    /// <summary><c>MS04</c> a <c>MS07</c>: ese servicio no responde.</summary>
    public string? Caido { get; set; }

    /// <summary>Ese servicio responde que no existe.</summary>
    public string? SinDato { get; set; }

    public Guid? SimulacionElegida { get; set; }

    public List<Guid> SimulacionesLeidas { get; } = [];

    Task<ProspectoLeido?> IProspectos.ObtenerAsync(Guid idProspecto, CancellationToken cancelacion) =>
        Responder(
            "MS04",
            new ProspectoLeido(
                Datos.Nombres,
                Datos.Cedula,
                Datos.Telefono,
                Correo,
                Condicion,
                35,
                "Comercio",
                Consentimiento
            )
        );

    Task<LeadLeido?> ILeads.ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        Responder("MS05", new LeadLeido("PJL-ABCDEFGH", Datos.Necesidad));

    Task<SolicitudLeida?> ISolicitudes.ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Responder(
            "MS06",
            new SolicitudLeida(
                5000m,
                24,
                "Capital de trabajo",
                1400m,
                OrigenDato.Declarado,
                "Tienda",
                OrigenDato.Declarado,
                SimulacionElegida
            )
        );

    Task<SimulacionLeida?> ISimulaciones.ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion)
    {
        SimulacionesLeidas.Add(idSimulacion);
        return Responder("MS07", new SimulacionLeida("v3", 0.156m, 244.82m, 5875.68m));
    }

    private Task<T?> Responder<T>(string servicio, T valor)
        where T : class
    {
        if (Caido == servicio)
        {
            return Task.FromException<T?>(
                new DependenciaNoDisponibleException(
                    Error.NoDisponible($"MS11.{servicio}_NO_DISPONIBLE", "No respondió.")
                )
            );
        }

        return Task.FromResult(SinDato == servicio ? null : valor);
    }
}
