using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Precalificaciones.Data;
using July.Services.Precalificaciones.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Precalificaciones.Shared.Data;

/// <summary>Esquema <c>ms09</c>.</summary>
public sealed class PrecalificacionDbContext(DbContextOptions<PrecalificacionDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms09)
{
    private const int RestriccionUnica = 1; // ORA-00001

    public DbSet<ReglaNegocio> Reglas => Set<ReglaNegocio>();

    /// <summary><c>false</c> si choca con una clave única; en ese caso descarta lo pendiente.</summary>
    public async Task<bool> GuardarSinChoqueAsync(CancellationToken cancelacion)
    {
        try
        {
            await SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) // Con varias filas a la vez llega como ORA-24381, con el ORA-00001 dentro.
            when (ex.InnerException is OracleException oracle
                && oracle.Errors.Cast<OracleError>().Any(e => e.Number == RestriccionUnica)
            )
        {
            ChangeTracker.Clear();
            return false;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new ReglaConfiguracion());
    }
}
