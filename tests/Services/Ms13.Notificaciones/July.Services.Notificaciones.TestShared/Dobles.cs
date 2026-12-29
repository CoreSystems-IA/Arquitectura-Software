using July.BuildingBlocks.Core.Messaging;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Notificaciones.TestShared;

public static class Datos
{
    public const string Contenido = "Hay un lead nuevo por atender.";

    public static readonly Guid Asesor = new("99999999-9999-9999-9999-999999999991");

    public static readonly DateTimeOffset Ahora = new(2027, 1, 4, 15, 0, 0, TimeSpan.Zero);

    public static EnviarAviso Pedido(
        RolColaborador? rol = RolColaborador.Asesor,
        Guid? colaborador = null,
        string? agencia = null,
        string contenido = Contenido
    ) =>
        new()
        {
            RolDestino = rol,
            IdColaboradorDestino = colaborador,
            Agencia = agencia,
            Contenido = contenido,
        };

    public static Aviso Aviso(
        RolColaborador? rol = RolColaborador.Asesor,
        Guid? colaborador = null,
        string? agencia = null,
        DateTimeOffset? en = null
    ) => Models.Aviso.Crear(Guid.NewGuid(), rol, colaborador, agencia, Contenido, en ?? Ahora);
}

public sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = ahora;

    public override DateTimeOffset GetUtcNow() => Ahora;
}

/// <summary>Los avisos y, como el outbox, los eventos que se guardan con ellos.</summary>
public sealed class AvisosEnMemoria : IAvisoRepositorio, IEventPublisher
{
    private readonly List<IntegrationEvent> _pendientes = [];
    private readonly List<LecturaAviso> _lecturas = [];

    public List<Aviso> Filas { get; } = [];

    public List<EnvioAviso> Envios { get; } = [];

    public List<LecturaAviso> Lecturas { get; } = [];

    public List<IntegrationEvent> Eventos { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado y antes se ejecuta, como la otra escritura.</summary>
    public Queue<Action> Choques { get; } = new();

    public Task<Aviso?> ObtenerAsync(Guid idAviso, CancellationToken cancelacion) =>
        Task.FromResult(Filas.Find(a => a.Id == idAviso));

    public Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Guid>>(Filas.Where(a => a.Toca(ahora)).Select(a => a.Id).Take(maximo).ToList());

    public Task<IReadOnlyList<AvisoLeido>> ListarAsync(
        Lector lector,
        bool soloNoLeidos,
        DateTimeOffset? antesDe,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<AvisoLeido>>(
            Filas
                .Where(a => lector.Ve(a) && !(a.CreadoEn >= antesDe))
                .Select(a => new AvisoLeido(a, Leido(a.Id, lector.IdColaborador)))
                .Where(a => !soloNoLeidos || a.LeidoEn is null)
                .OrderByDescending(a => a.Aviso.CreadoEn)
                .Take(maximo)
                .ToList()
        );

    public Task<DateTimeOffset?> LeidoEnAsync(Guid idAviso, Guid idColaborador, CancellationToken cancelacion) =>
        Task.FromResult(Leido(idAviso, idColaborador));

    public void Agregar(Aviso aviso) => Filas.Add(aviso);

    public void Agregar(EnvioAviso envio) => Envios.Add(envio);

    public void Agregar(LecturaAviso lectura) => _lecturas.Add(lectura);

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        _pendientes.Add(evento);
        return Task.CompletedTask;
    }

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = !Choques.TryDequeue(out var otra);
        otra?.Invoke();
        if (guarda)
        {
            Eventos.AddRange(_pendientes);
            Lecturas.AddRange(_lecturas);
        }

        _pendientes.Clear();
        _lecturas.Clear();
        return Task.FromResult(guarda);
    }

    private DateTimeOffset? Leido(Guid aviso, Guid colaborador) =>
        Lecturas.Find(l => l.IdAviso == aviso && l.IdColaborador == colaborador)?.LeidoEn;
}

/// <summary>El servicio de notificaciones: falla las primeras <c>Fallos</c> veces.</summary>
public sealed class ServicioFalso : IServicioNotificaciones
{
    public List<AvisoSaliente> Enviados { get; } = [];

    public int Fallos { get; set; }

    public Exception? Error { get; set; }

    public Task EnviarAsync(AvisoSaliente aviso, CancellationToken cancelacion)
    {
        if (Error is not null)
        {
            throw Error;
        }

        if (Fallos > 0)
        {
            Fallos--;
            throw new ServicioNotificacionesNoDisponibleException();
        }

        lock (Enviados)
        {
            Enviados.Add(aviso);
        }

        return Task.CompletedTask;
    }
}
