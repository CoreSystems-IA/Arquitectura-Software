using July.Services.Entrega.Contracts;
using July.Services.Entrega.Models;
using July.Services.Entrega.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Entrega.Data;

public sealed class SincronizacionRepositorio(EntregaDbContext contexto) : ISincronizacionRepositorio
{
    public Task<SincronizacionCrm?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        contexto.Sincronizaciones.SingleOrDefaultAsync(s => s.IdLead == idLead, cancelacion);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(
        DateTimeOffset ahora,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Sincronizaciones.Where(s =>
                s.Estado == EstadoSincronizacion.Pendiente
                && s.ProximoIntento <= ahora
                && (s.EnVueloHasta == null || s.EnVueloHasta <= ahora)
            )
            .OrderBy(s => s.ProximoIntento)
            .Select(s => s.IdLead)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<SincronizacionCrm>> ListarAsync(
        EstadoSincronizacion? estado,
        int maximo,
        CancellationToken cancelacion
    )
    {
        var consulta = contexto.Sincronizaciones.AsNoTracking();
        if (estado is { } e)
        {
            consulta = consulta.Where(s => s.Estado == e);
        }

        return await consulta
            .OrderByDescending(s => s.ActualizadoEn)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);
    }

    public async Task<bool> EsDeOtroAsync(string idCrm, Guid idLead, CancellationToken cancelacion) =>
        await contexto
            .Sincronizaciones.Where(s => s.IdCrm == idCrm && s.IdLead != idLead)
            .CountAsync(cancelacion)
            .ConfigureAwait(false) > 0;

    public void Agregar(SincronizacionCrm entrega) => contexto.Sincronizaciones.Add(entrega);

    public void Olvidar() => contexto.ChangeTracker.Clear();

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
