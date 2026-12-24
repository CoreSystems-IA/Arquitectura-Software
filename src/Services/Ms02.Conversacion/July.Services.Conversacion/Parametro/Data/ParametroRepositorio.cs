using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Conversaciones.Data;

public sealed class ParametroRepositorio(ConversacionDbContext contexto) : IParametroRepositorio
{
    public Task<Parametro?> ObtenerAsync(Guid idParametro, CancellationToken cancelacion) =>
        contexto.Parametros.SingleOrDefaultAsync(p => p.IdParametro == idParametro, cancelacion);

    public Task<Parametro?> BuscarVigenteAsync(string clave, CancellationToken cancelacion) =>
        contexto.Parametros.AsNoTracking().SingleOrDefaultAsync(p => p.Clave == clave && p.Vigente, cancelacion);

    public async Task<IReadOnlyList<Parametro>> VigentesAsync(CancellationToken cancelacion) =>
        await contexto.Parametros.AsNoTracking().Where(p => p.Vigente).ToListAsync(cancelacion).ConfigureAwait(false);

    public async Task<IReadOnlyList<Parametro>> PendientesAsync(string clave, CancellationToken cancelacion) =>
        await contexto
            .Parametros.AsNoTracking()
            .Where(p => p.Clave == clave && p.AprobadoPor == null)
            .OrderBy(p => p.PublicadoEn)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<string>> VersionesAsync(string clave, CancellationToken cancelacion) =>
        await contexto
            .Parametros.Where(p => p.Clave == clave)
            .Select(p => p.Version)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public Task<bool> ProponerAsync(Parametro parametro, CancellationToken cancelacion)
    {
        contexto.Parametros.Add(parametro);
        return GuardarAsync(() => contexto.SaveChangesAsync(cancelacion));
    }

    public Task<bool> PublicarAsync(Parametro parametro, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(parametro);
        return GuardarAsync(async () =>
        {
            await using var transaccion = await contexto
                .Database.BeginTransactionAsync(cancelacion)
                .ConfigureAwait(false);
            // Antes de actualizar: el índice de «una sola vigente» se comprueba en cada sentencia.
            await contexto
                .Parametros.Where(p => p.Clave == parametro.Clave && p.Vigente)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Vigente, false), cancelacion)
                .ConfigureAwait(false);
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            await transaccion.CommitAsync(cancelacion).ConfigureAwait(false);
        });
    }

    public Task<bool> DescartarAsync(Parametro parametro, CancellationToken cancelacion)
    {
        contexto.Parametros.Remove(parametro);
        return GuardarAsync(() => contexto.SaveChangesAsync(cancelacion));
    }

    private async Task<bool> GuardarAsync(Func<Task> guardar)
    {
        try
        {
            await guardar().ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || Choques.EsRestriccionUnica(ex))
        {
            // También descarta el evento y el aviso del intento perdido.
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}
