using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Entrega.Data;
using July.Services.Entrega.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Entrega.Shared.Data;

/// <summary>Esquema <c>ms11</c>. El modelo se cachea por proceso: el cifrador debe ser único (singleton).</summary>
public sealed class EntregaDbContext(DbContextOptions<EntregaDbContext> opciones, CifradorColumna cifrador)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms11)
{
    private const int RestriccionUnica = 1; // ORA-00001

    public DbSet<FichaLead> Fichas => Set<FichaLead>();

    public DbSet<SincronizacionCrm> Sincronizaciones => Set<SincronizacionCrm>();

    public DbSet<ReglaNegocio> Reglas => Set<ReglaNegocio>();

    /// <summary>
    /// <c>false</c> si otro escribió antes o choca con una clave única; en ese caso descarta lo pendiente.
    /// </summary>
    public async Task<bool> GuardarSinChoqueAsync(CancellationToken cancelacion)
    {
        try
        {
            await SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) // Con varias filas a la vez llega como ORA-24381, con el ORA-00001 dentro.
            when (ex is DbUpdateConcurrencyException
                || (
                    ex.InnerException is OracleException oracle
                    && oracle.Errors.Cast<OracleError>().Any(e => e.Number == RestriccionUnica)
                )
            )
        {
            ChangeTracker.Clear();
            return false;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new FichaConfiguracion(cifrador));
        modelBuilder.ApplyConfiguration(new SincronizacionConfiguracion());
        modelBuilder.ApplyConfiguration(new ReglaConfiguracion());
    }
}
