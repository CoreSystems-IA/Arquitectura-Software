using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Models;
using July.Services.Auditoria.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Auditoria.Data;

public sealed class BitacoraRepositorio(AuditoriaDbContext contexto) : IBitacoraRepositorio
{
    public void Agregar(IEnumerable<EventoBitacora> eventos, IEnumerable<Vinculo> vinculos)
    {
        contexto.Eventos.AddRange(eventos);
        foreach (var vinculo in vinculos.Distinct())
        {
            contexto.Vinculos.Add(vinculo);
        }
    }

    public async Task<IReadOnlyList<EventoBitacora>> ListarAsync(
        FiltroBitacora filtro,
        int maximo,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var consulta = contexto.Eventos.AsNoTracking().Where(e => e.Secuencia > filtro.DespuesDe);
        if (filtro.Entidad is { } entidad)
        {
            consulta = consulta.Where(e => e.Entidad == entidad);
        }

        if (filtro.IdEntidad is { } id)
        {
            consulta = consulta.Where(e => e.IdEntidad == id);
        }

        return await EnRango(consulta, filtro.Desde, filtro.Hasta)
            .OrderBy(e => e.Secuencia)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Vinculo>> HijosAsync(
        string entidadPadre,
        IReadOnlyList<Guid> idsPadre,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Vinculos.AsNoTracking()
            .Where(v => v.EntidadPadre == entidadPadre && idsPadre.Contains(v.IdPadre))
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<EventoBitacora>> DeAsync(IReadOnlyList<Guid> ids, CancellationToken cancelacion) =>
        await contexto
            .Eventos.AsNoTracking()
            .Where(e => ids.Contains(e.IdEntidad))
            .OrderBy(e => e.OcurridoEn)
            .ThenBy(e => e.Secuencia)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public Task<int> ContarAsync(
        string entidad,
        string atributo,
        IReadOnlyList<string>? valores,
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        CancellationToken cancelacion
    )
    {
        var consulta = contexto.Eventos.Where(e => e.Entidad == entidad && e.Atributo == atributo);
        if (valores is not null)
        {
            consulta = consulta.Where(e => valores.Contains(e.ValorNuevo!));
        }

        return EnRango(consulta, desde, hasta).Select(e => e.IdEntidad).Distinct().CountAsync(cancelacion);
    }

    public Task<int> ContarLeadsConCitaAsync(
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        CancellationToken cancelacion
    )
    {
        var citas = EnRango(contexto.Eventos.Where(e => e.Entidad == "Cita"), desde, hasta);
        return contexto
            .Vinculos.Where(v =>
                v.Entidad == "Cita" && v.EntidadPadre == "Lead" && citas.Any(e => e.IdEntidad == v.IdEntidad)
            )
            .Select(v => v.IdPadre)
            .Distinct()
            .CountAsync(cancelacion);
    }

    private static IQueryable<EventoBitacora> EnRango(
        IQueryable<EventoBitacora> consulta,
        DateTimeOffset? desde,
        DateTimeOffset? hasta
    )
    {
        if (desde is { } d)
        {
            consulta = consulta.Where(e => e.OcurridoEn >= d);
        }

        return hasta is { } h ? consulta.Where(e => e.OcurridoEn <= h) : consulta;
    }
}
