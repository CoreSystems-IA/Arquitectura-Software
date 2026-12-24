using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Recursos;
using July.Services.Simulaciones.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Simulaciones.Shared.Data;

/// <summary>Esquema <c>ms07</c>.</summary>
public sealed class SimulacionDbContext(DbContextOptions<SimulacionDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms07)
{
    public DbSet<Models.Simulacion> Simulaciones => Set<Models.Simulacion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new SimulacionConfiguracion());
    }
}
