using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Canales.Data;
using July.Services.Canales.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Canales.Shared.Data;

/// <summary>Esquema <c>ms01</c>.</summary>
public sealed class CanalesDbContext(DbContextOptions<CanalesDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms01)
{
    public DbSet<Campana> Campanas => Set<Campana>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new CampanaConfiguracion());
    }
}
