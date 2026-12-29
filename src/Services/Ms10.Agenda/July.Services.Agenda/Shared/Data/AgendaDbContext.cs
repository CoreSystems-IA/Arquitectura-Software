using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Agenda.Data;
using July.Services.Agenda.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Agenda.Shared.Data;

/// <summary>Esquema <c>ms10</c>.</summary>
public sealed class AgendaDbContext(DbContextOptions<AgendaDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms10)
{
    private const int RestriccionUnica = 1; // ORA-00001

    public DbSet<Models.Agencia> Agencias => Set<Models.Agencia>();

    public DbSet<HorarioAgencia> Horarios => Set<HorarioAgencia>();

    public DbSet<Cita> Citas => Set<Cita>();

    public DbSet<AsesorLead> Asesores => Set<AsesorLead>();

    /// <summary>
    /// <c>false</c> si choca con una clave única o con la versión de la fila; en ese caso descarta lo pendiente.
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
        modelBuilder.ApplyConfiguration(new AgenciaConfiguracion());
        modelBuilder.ApplyConfiguration(new HorarioAgenciaConfiguracion());
        modelBuilder.ApplyConfiguration(new CitaConfiguracion());
        modelBuilder.ApplyConfiguration(new AsesorLeadConfiguracion());
    }
}
