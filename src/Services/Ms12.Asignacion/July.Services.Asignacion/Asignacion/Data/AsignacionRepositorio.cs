using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Models;
using July.Services.Asignacion.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Asignacion.Data;

public sealed class AsignacionRepositorio(AsignacionDbContext contexto) : IAsignacionRepositorio
{
    public Task<Models.Asignacion?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        contexto.Asignaciones.SingleOrDefaultAsync(a => a.IdLead == idLead, cancelacion);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(
        DateTimeOffset ahora,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Asignaciones.Where(a => a.ProximoIntentoEn <= ahora)
            .OrderBy(a => a.ProximoIntentoEn)
            .Select(a => a.IdLead)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> PorReactivarAsync(
        DateTimeOffset ahora,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Asignaciones.Where(a => a.ReactivarEn <= ahora)
            .OrderBy(a => a.ReactivarEn)
            .Select(a => a.IdLead)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Models.Asignacion>> ListarAsync(
        EstadoAsignacion? estado,
        Guid? idAsesor,
        int maximo,
        CancellationToken cancelacion
    )
    {
        var consulta = contexto.Asignaciones.AsNoTracking().Where(a => a.Linea != null);
        if (estado is { } e)
        {
            consulta = consulta.Where(a => a.Estado == e);
        }

        if (idAsesor is { } asesor)
        {
            consulta = consulta.Where(a => a.IdAsesor == asesor);
        }

        // No por id: RAW(16) no ordena los Guid por antigüedad.
        return await consulta
            .OrderByDescending(a => a.CreadaEn)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Models.Asignacion>> DeLeadsAsync(
        IReadOnlyCollection<Guid> leads,
        Guid? idAsesor,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Asignaciones.AsNoTracking()
            .Where(a => a.Linea != null && leads.Contains(a.IdLead) && (idAsesor == null || a.IdAsesor == idAsesor))
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, int>> CargasAsync(
        IReadOnlyCollection<Guid> asesores,
        CancellationToken cancelacion
    )
    {
        var ids = asesores.Select(a => (Guid?)a).ToList();
        var filas = await contexto
            .Asignaciones.Where(a =>
                ids.Contains(a.IdAsesor)
                && (a.Estado == EstadoAsignacion.Asignado || a.Estado == EstadoAsignacion.EnGestion)
            )
            .GroupBy(a => a.IdAsesor)
            .Select(g => new { Asesor = g.Key, Carga = g.Count() })
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);
        return filas.ToDictionary(f => f.Asesor!.Value, f => f.Carga);
    }

    public void Agregar(Models.Asignacion asignacion) => contexto.Asignaciones.Add(asignacion);

    public void Olvidar() => contexto.ChangeTracker.Clear();

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
