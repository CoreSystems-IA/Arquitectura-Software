using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Models;
using July.Services.Catalogo.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Catalogo.Data;

public sealed class LineaRepositorio(CatalogoDbContext contexto) : ILineaRepositorio
{
    private const int RestriccionUnica = 1; // ORA-00001

    public async Task<IReadOnlyList<LineaCredito>> VigentesAsync(CancellationToken cancelacion) =>
        await contexto
            .Versiones.AsNoTracking()
            .AsSingleQuery()
            .Where(v => v.Vigente)
            .OrderBy(v => v.Codigo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public Task<LineaCredito?> BuscarVigenteAsync(string codigo, CancellationToken cancelacion) =>
        contexto.Versiones.AsSingleQuery().SingleOrDefaultAsync(v => v.Codigo == codigo && v.Vigente, cancelacion);

    public Task<LineaCredito?> ObtenerVersionAsync(Guid idLineaVersion, CancellationToken cancelacion) =>
        contexto.Versiones.AsSingleQuery().SingleOrDefaultAsync(v => v.IdLineaVersion == idLineaVersion, cancelacion);

    public async Task<IReadOnlyList<string>> CodigosAsync(CancellationToken cancelacion) =>
        await contexto.Lineas.Select(l => l.Codigo).ToListAsync(cancelacion).ConfigureAwait(false);

    public Task<int> ContarVersionesAsync(string codigo, CancellationToken cancelacion) =>
        contexto.Versiones.CountAsync(v => v.Codigo == codigo, cancelacion);

    public Task<LineaTasa?> TasaAsync(string clave, CancellationToken cancelacion) =>
        contexto.Tasas.SingleOrDefaultAsync(t => t.Clave == clave, cancelacion);

    public void Agregar(LineaCredito version) => contexto.Versiones.Add(version);

    public void Agregar(Linea linea) => contexto.Lineas.Add(linea);

    public void Agregar(LineaTasa tasa) => contexto.Tasas.Add(tasa);

    public async Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        try
        {
            // EF actualiza antes de insertar: la versión vieja suelta la vigencia antes de que entre la nueva.
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex)
            when (ex is DbUpdateConcurrencyException
                || ex.InnerException is OracleException { Number: RestriccionUnica }
            )
        {
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}
