using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Asignacion.Data;
using July.Services.Asignacion.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Asignacion.Shared.Data;

/// <summary>Esquema <c>ms12</c>. El modelo se cachea por proceso: el cifrador debe ser único (singleton).</summary>
public sealed class AsignacionDbContext(DbContextOptions<AsignacionDbContext> opciones, CifradorColumna cifrador)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms12)
{
    private const int RestriccionUnica = 1; // ORA-00001

    public DbSet<Models.Colaborador> Colaboradores => Set<Models.Colaborador>();

    public DbSet<AsesorComercial> Asesores => Set<AsesorComercial>();

    public DbSet<Models.Asignacion> Asignaciones => Set<Models.Asignacion>();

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
        modelBuilder.ApplyConfiguration(new ColaboradorConfiguracion(cifrador));
        modelBuilder.ApplyConfiguration(new AsesorComercialConfiguracion());
        modelBuilder.ApplyConfiguration(new AsignacionConfiguracion());
        modelBuilder.ApplyConfiguration(new ReglaConfiguracion());
    }
}
