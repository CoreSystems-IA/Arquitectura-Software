using July.BuildingBlocks.Core.Messaging;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Models;

namespace July.Services.Agenda.TestShared;

public static class Datos
{
    public const string Agencia = "LOJA";

    public static readonly Guid Personal = new("88888888-8888-8888-8888-888888888888");

    public static readonly DateTimeOffset Ahora = new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A las 15:00 UTC, 10:00 en Ecuador.</summary>
    public static DateTimeOffset Horario(int dia = 5, int hora = 15) => new(2027, 1, dia, hora, 0, 0, TimeSpan.Zero);
}

public sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = ahora;

    public override DateTimeOffset GetUtcNow() => Ahora;
}

/// <summary>
/// Los dos repositorios y el outbox. Lo leído es una copia: nada cambia hasta que se guarda, como con la base.
/// </summary>
public sealed class AgendaEnMemoria : IAgenciaRepositorio, ICitaRepositorio, IEventPublisher
{
    private static readonly System.Reflection.MethodInfo Clonar = typeof(object).GetMethod(
        "MemberwiseClone",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    )!;

    private readonly List<IntegrationEvent> _pendientes = [];
    private readonly List<Action> _cambios = [];

    public Dictionary<Guid, AsesorLead> Asesores { get; } = [];

    public Dictionary<string, Models.Agencia> Agencias { get; } = [];

    public SortedSet<(string Agencia, DateTimeOffset FechaHora)> Horarios { get; } = [];

    public Dictionary<Guid, Cita> Citas { get; } = [];

    public List<IntegrationEvent> Eventos { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado; antes hace lo que habría hecho la otra petición.</summary>
    public Queue<Action> Choques { get; } = new();

    /// <summary>Con la agencia activa y los horarios publicados.</summary>
    public static AgendaEnMemoria Con(params DateTimeOffset[] horarios)
    {
        var agenda = new AgendaEnMemoria();
        agenda.Agencias[Datos.Agencia] = new(Datos.Agencia, "Matriz Loja", true);
        foreach (var h in horarios)
        {
            agenda.Horarios.Add((Datos.Agencia, h));
        }

        return agenda;
    }

    Task<Models.Agencia?> IAgenciaRepositorio.ObtenerAsync(string codigo, CancellationToken cancelacion)
    {
        if (!Agencias.TryGetValue(codigo, out var guardada))
        {
            return Task.FromResult<Models.Agencia?>(null);
        }

        var copia = new Models.Agencia(guardada.Codigo, guardada.Nombre, guardada.Activa);
        _cambios.Add(() => Agencias[codigo] = copia);
        return Task.FromResult<Models.Agencia?>(copia);
    }

    public Task<IReadOnlyList<Models.Agencia>> ActivasAsync(CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Models.Agencia>>([
            .. Agencias.Values.Where(a => a.Activa).OrderBy(a => a.Codigo, StringComparer.Ordinal),
        ]);

    public Task<IReadOnlyList<DateTimeOffset>> PublicadosAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<DateTimeOffset>>([
            .. Horarios
                .Where(h => h.Agencia == agencia && h.FechaHora >= desde && h.FechaHora <= hasta)
                .Select(h => h.FechaHora),
        ]);

    public Task<IReadOnlyList<DateTimeOffset>> LibresAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset? hasta,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<DateTimeOffset>>([
            .. Horarios
                .Where(h => h.Agencia == agencia && h.FechaHora >= desde && !(h.FechaHora > hasta))
                .Select(h => h.FechaHora)
                .Where(f => !Citas.Values.Any(c => c.Agencia == agencia && c.FechaHora == f))
                .Take(maximo),
        ]);

    public Task<IReadOnlyList<Cita>> DeAsesorAsync(
        Guid idAsesor,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Cita>>([
            .. Citas
                .Values.Where(c => c.FechaHora >= desde && c.FechaHora <= hasta)
                .Where(c => Asesores.GetValueOrDefault(c.IdLead)?.IdAsesor == idAsesor)
                .OrderBy(c => c.FechaHora)
                .Take(maximo),
        ]);

    public Task<IReadOnlyList<Cita>> DeAgenciaAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Cita>>([
            .. Citas
                .Values.Where(c => c.Agencia == agencia && c.FechaHora >= desde && c.FechaHora <= hasta)
                .OrderBy(c => c.FechaHora)
                .Take(maximo),
        ]);

    Task<Cita?> ICitaRepositorio.ObtenerAsync(Guid idCita, CancellationToken cancelacion) =>
        Task.FromResult(Citas.TryGetValue(idCita, out var cita) ? Copia(cita) : null);

    public Task<Cita?> EnHorarioAsync(string agencia, DateTimeOffset fechaHora, CancellationToken cancelacion) =>
        Task.FromResult(
            Citas.Values.SingleOrDefault(c => c.Agencia == agencia && c.FechaHora == fechaHora) is { } c
                ? Copia(c)
                : null
        );

    public Task<IReadOnlyList<Cita>> DeLeadAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Cita>>([
            .. Citas.Values.Where(c => c.IdLead == idLead).OrderBy(c => c.FechaHora).Select(Copia),
        ]);

    public void Agregar(Models.Agencia agencia) => _cambios.Add(() => Agencias.Add(agencia.Codigo, agencia));

    public void Agregar(HorarioAgencia horario) =>
        _cambios.Add(() => Horarios.Add((horario.Agencia, horario.FechaHora)));

    public void Agregar(Cita cita) => _cambios.Add(() => Citas.Add(cita.IdCita, cita));

    public Task<IReadOnlyList<Guid>> ConAvisoAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Guid>>([
            .. Citas
                .Values.Where(c => c.ProximoAvisoEn <= ahora)
                .OrderBy(c => c.ProximoAvisoEn)
                .Take(maximo)
                .Select(c => c.IdCita),
        ]);

    public Task<AsesorLead?> AsesorDeAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Asesores.GetValueOrDefault(idLead));

    public void Agregar(AsesorLead asesor) => _cambios.Add(() => Asesores[asesor.IdLead] = asesor);

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        _pendientes.Add(evento);
        return Task.CompletedTask;
    }

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var guarda = !Choques.TryDequeue(out var choque);
        if (guarda)
        {
            _cambios.ForEach(c => c());
            Eventos.AddRange(_pendientes);
        }

        _cambios.Clear();
        _pendientes.Clear();
        choque?.Invoke();
        return Task.FromResult(guarda);
    }

    private Cita Copia(Cita original)
    {
        // Copia superficial: todos los campos son valores, así no hay que repetirlos aquí.
        var copia = (Cita)Clonar.Invoke(original, null)!;
        _cambios.Add(() => Citas[copia.IdCita] = copia);
        return copia;
    }
}
