using System.Security.Cryptography;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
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

    public static CifradorColumna Cifrador() => new(new Llaves());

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

public sealed class Llaves : IProveedorLlaves
{
    private static readonly byte[] Llave = RandomNumberGenerator.GetBytes(32);

    public byte VersionVigente => 1;

    public ReadOnlySpan<byte> LlaveCifrado(byte version) => Llave;

    public ReadOnlySpan<byte> LlaveIndice() => Llave;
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

    public Task<IReadOnlyList<FichaLead>> DelProspectoAsync(Guid idProspecto, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<FichaLead>>(Filas.Where(f => f.IdProspecto == idProspecto).ToList());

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

/// <summary>La bandeja del CRM. Guarda los eventos publicados en <paramref name="salida"/>.</summary>
public sealed class SincronizacionesEnMemoria(FichasEnMemoria salida) : ISincronizacionRepositorio
{
    public List<Models.SincronizacionCrm> Filas { get; } = [];

    public Task<Models.SincronizacionCrm?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Filas.Find(f => f.IdLead == idLead));

    public Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Filas.Where(f => f.Toca(ahora)).Select(f => f.IdLead).Take(maximo).ToList()
        );

    public Task<IReadOnlyList<Models.SincronizacionCrm>> ListarAsync(
        EstadoSincronizacion? estado,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Models.SincronizacionCrm>>(
            Filas
                .Where(f => estado is null || f.Estado == estado)
                .OrderByDescending(f => f.ActualizadoEn)
                .Take(maximo)
                .ToList()
        );

    public Task<bool> EsDeOtroAsync(string idCrm, Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Filas.Exists(f => f.IdCrm == idCrm && f.IdLead != idLead));

    public void Agregar(Models.SincronizacionCrm entrega) => Filas.Add(entrega);

    public void Olvidar() { }

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => salida.GuardarAsync(cancelacion);
}

/// <summary>El CRM en memoria, con fallos a voluntad.</summary>
public sealed class CrmFalso : ICrmCooperativa
{
    public Dictionary<string, LeadCrm> Registros { get; } = [];

    /// <summary>Único donde varias pruebas comparten la base: el idCRM no se repite entre leads.</summary>
    public string Prefijo { get; init; } = "CRM";

    /// <summary>Cuántas de las próximas llamadas fallan.</summary>
    public int Fallos { get; set; }

    public int Envios { get; private set; }

    /// <summary>Lo que pasa mientras el envío está en vuelo.</summary>
    public Func<Task>? AlEnviar { get; set; }

    public Task<string?> BuscarLeadAsync(string? cedula, string? telefono, CancellationToken cancelacion)
    {
        Comprobar();
        return Task.FromResult<string?>(
            Registros.FirstOrDefault(r => r.Value.Cedula == cedula || r.Value.Telefono == telefono).Key
        );
    }

    public async Task<string> SincronizarLeadAsync(LeadCrm lead, string? idCrm, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(lead);
        Comprobar();
        Envios++;
        var id = idCrm ?? $"{Prefijo}-{Registros.Count + 1}";
        Registros[id] = lead;
        if (AlEnviar is { } antes)
        {
            AlEnviar = null;
            await antes();
        }

        return id;
    }

    private void Comprobar()
    {
        if (Fallos > 0)
        {
            Fallos--;
            throw new CrmNoDisponibleException();
        }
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

    /// <summary>Lo que MS-05 dice del lead.</summary>
    public EstadoLead EstadoDelLead { get; set; } = EstadoLead.Precalificado;

    public string? MotivoCierre { get; set; }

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
        Responder("MS05", new LeadLeido("PJL-ABCDEFGH", Datos.Necesidad, EstadoDelLead, MotivoCierre));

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
