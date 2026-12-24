using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Conversaciones.Data;

public sealed class PlantillaRepositorio(ConversacionDbContext contexto) : IPlantillaRepositorio
{
    public Task<PlantillaMensaje?> VigenteAsync(TipoPlantilla tipo, CancellationToken cancelacion) =>
        contexto
            .Plantillas.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Tipo == tipo && p.Clave == null && p.Vigente, cancelacion);

    public async Task<IReadOnlyList<PlantillaMensaje>> VigentesAsync(CancellationToken cancelacion) =>
        await contexto
            .Plantillas.AsNoTracking()
            .Where(p => p.Vigente)
            .OrderBy(p => p.Tipo)
            .ThenBy(p => p.Clave)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<bool> PublicarAsync(PlantillaMensaje plantilla, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(plantilla);
        try
        {
            await using var transaccion = await contexto
                .Database.BeginTransactionAsync(cancelacion)
                .ConfigureAwait(false);
            // Antes de insertar: el índice de «una sola vigente» se comprueba en cada sentencia.
            await contexto
                .Plantillas.Where(p => p.Tipo == plantilla.Tipo && p.Clave == plantilla.Clave && p.Vigente)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Vigente, false), cancelacion)
                .ConfigureAwait(false);
            contexto.Plantillas.Add(plantilla);
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            await transaccion.CommitAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (Choques.EsRestriccionUnica(ex))
        {
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}
