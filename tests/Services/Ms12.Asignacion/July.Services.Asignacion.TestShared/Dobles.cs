using System.Security.Cryptography;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Models;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Asignacion.TestShared;

public static class Datos
{
    public const string Nombre = "Asesor Ficticio";
    public const string Correo = "asesor.ficticio@prueba.test";
    public const string Linea = "MICRO";
    public const string Agencia = "LOJA-01";
    public const string OtraAgencia = "LOJA-02";

    public static readonly Guid Jefe = new("88888888-8888-8888-8888-888888888888");

    public static readonly DateTimeOffset Ahora = new(2027, 1, 4, 15, 0, 0, TimeSpan.Zero);

    public static CifradorColumna Cifrador() => new(new Llaves());

    public static Dictionary<string, string> Parametros(string carga = "10", string plazo = "120") =>
        new() { ["cargaMaxima"] = carga, ["plazoAtencion"] = plazo };

    public static Models.ReglaNegocio Regla(string carga = "10", string plazo = "120") =>
        Models.ReglaNegocio.Publicar(Guid.NewGuid(), "v1", Parametros(carga, plazo), Jefe, Ahora);

    public static AsesorComercial Asesor(
        string agencia = Agencia,
        bool disponible = true,
        Guid? id = null,
        params string[] lineas
    )
    {
        var asesor = new AsesorComercial(id ?? Guid.NewGuid());
        var correo = $"{asesor.IdColaborador:N}@prueba.test";
        asesor.Actualizar(Nombre, RolColaborador.Asesor, agencia, correo, Cifrador().Indice(correo));
        asesor.AtenderLineas(lineas.Length > 0 ? lineas : [Linea]);
        asesor.MarcarDisponibilidad(disponible);
        return asesor;
    }

    public static LeadSincronizado Sincronizado(Guid? lead = null, EstadoLead estado = EstadoLead.Precalificado) =>
        new(lead ?? Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Linea, estado) { OcurridoEn = Ahora };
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

/// <summary>MS-11. <c>null</c>: no respondió.</summary>
public sealed class CriteriosDoble : ICriteriosPrioridad
{
    public int? Maximo { get; set; } = 2;

    public Task<int?> MaxReactivacionesAsync(CancellationToken cancelacion) => Task.FromResult(Maximo);
}

/// <summary>Los tres repositorios y, como el outbox, los eventos que se guardan con ellos.</summary>
public sealed class AsignacionesEnMemoria
    : IAsignacionRepositorio,
        IColaboradorRepositorio,
        IReglaRepositorio,
        IEventPublisher
{
    private readonly List<IntegrationEvent> _pendientes = [];

    public List<Models.Asignacion> Filas { get; } = [];

    public List<Models.Colaborador> Colaboradores { get; } = [];

    public List<Models.ReglaNegocio> Reglas { get; } = [];

    public List<IntegrationEvent> Eventos { get; } = [];

    public IEnumerable<EnviarAviso> Avisos => Eventos.OfType<EnviarAviso>();

    /// <summary>Cada elemento hace fallar un guardado.</summary>
    public int Choques { get; set; }

    /// <summary>Lo que un choque real desharía al releer: este doble no descarta los objetos.</summary>
    public Action? AlChocar { get; set; }

    Task<Models.Asignacion?> IAsignacionRepositorio.ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Filas.Find(a => a.IdLead == idLead));

    public Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Filas
                .Where(a => a.ProximoIntentoEn <= ahora)
                .OrderBy(a => a.ProximoIntentoEn)
                .Select(a => a.IdLead)
                .Take(maximo)
                .ToList()
        );

    public Task<IReadOnlyList<Models.Asignacion>> ListarAsync(
        EstadoAsignacion? estado,
        Guid? idAsesor,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Models.Asignacion>>(
            Filas
                .Where(a => a.Linea is not null)
                .Where(a => estado is null || a.Estado == estado)
                .Where(a => idAsesor is null || a.IdAsesor == idAsesor)
                .OrderByDescending(a => a.CreadaEn)
                .Take(maximo)
                .ToList()
        );

    public Task<IReadOnlyList<Models.Asignacion>> DeLeadsAsync(
        IReadOnlyCollection<Guid> leads,
        Guid? idAsesor,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Models.Asignacion>>(
            Filas
                .Where(a => a.Linea is not null && leads.Contains(a.IdLead))
                .Where(a => idAsesor is null || a.IdAsesor == idAsesor)
                .ToList()
        );

    public Task<IReadOnlyDictionary<Guid, int>> CargasAsync(
        IReadOnlyCollection<Guid> asesores,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(
            Filas
                .Where(a => a.Estado is EstadoAsignacion.Asignado or EstadoAsignacion.EnGestion)
                .Where(a => asesores.Contains(a.IdAsesor!.Value))
                .GroupBy(a => a.IdAsesor!.Value)
                .ToDictionary(g => g.Key, g => g.Count())
        );

    public Task<IReadOnlyList<Guid>> PorReactivarAsync(
        DateTimeOffset ahora,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Filas.Where(a => a.ReactivarEn <= ahora).Select(a => a.IdLead).Take(maximo).ToList()
        );

    public void Agregar(Models.Asignacion asignacion) => Filas.Add(asignacion);

    public void Olvidar() => _pendientes.Clear();

    Task<Models.Colaborador?> IColaboradorRepositorio.ObtenerAsync(Guid idColaborador, CancellationToken cancelacion) =>
        Task.FromResult(Colaboradores.Find(c => c.IdColaborador == idColaborador));

    public Task<bool> CorreoEnUsoAsync(byte[] correoIndice, Guid salvo, CancellationToken cancelacion) =>
        Task.FromResult(
            Colaboradores.Exists(c => c.IdColaborador != salvo && c.CorreoIndice.SequenceEqual(correoIndice))
        );

    public Task<IReadOnlyList<Models.Colaborador>> ListarAsync(
        RolColaborador? rol,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Models.Colaborador>>(
            Colaboradores.Where(c => rol is null || c.Rol == rol).Take(maximo).ToList()
        );

    public Task<IReadOnlyList<AsesorComercial>> DisponiblesAsync(string linea, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<AsesorComercial>>(
            Colaboradores.OfType<AsesorComercial>().Where(a => a.Disponible && a.Productos.Contains(linea)).ToList()
        );

    public void Agregar(Models.Colaborador colaborador) => Colaboradores.Add(colaborador);

    Task<Models.ReglaNegocio?> IReglaRepositorio.ObtenerAsync(Guid idRegla, CancellationToken cancelacion) =>
        Task.FromResult(Reglas.Find(r => r.IdRegla == idRegla));

    public Task<Models.ReglaNegocio?> VigenteAsync(CancellationToken cancelacion) =>
        Task.FromResult(Reglas.Find(r => r.Vigente));

    public Task<int> ContarAsync(CancellationToken cancelacion) => Task.FromResult(Reglas.Count);

    public void Agregar(Models.ReglaNegocio regla) => Reglas.Add(regla);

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
            AlChocar?.Invoke();
        }

        _pendientes.Clear();
        return Task.FromResult(guarda);
    }
}
