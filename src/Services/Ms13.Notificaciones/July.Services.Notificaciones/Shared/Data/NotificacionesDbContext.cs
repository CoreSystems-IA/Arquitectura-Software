using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Notificaciones.Data;
using July.Services.Notificaciones.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Notificaciones.Shared.Data;

/// <summary>Esquema <c>ms13</c>.</summary>
public sealed class NotificacionesDbContext(DbContextOptions<NotificacionesDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms13)
{
    private const int RestriccionUnica = 1; // ORA-00001

    public DbSet<Aviso> Avisos => Set<Aviso>();

    public DbSet<EnvioAviso> Envios => Set<EnvioAviso>();

    public DbSet<LecturaAviso> Lecturas => Set<LecturaAviso>();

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
        var configuraciones = new AvisoConfiguraciones();
        modelBuilder.ApplyConfiguration<Aviso>(configuraciones);
        modelBuilder.ApplyConfiguration<EnvioAviso>(configuraciones);
        modelBuilder.ApplyConfiguration<LecturaAviso>(configuraciones);
    }
}
