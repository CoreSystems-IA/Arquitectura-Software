using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Catalogo.Data;
using July.Services.Catalogo.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Catalogo.Shared.Data;

/// <summary>Esquema <c>ms08</c>.</summary>
public sealed class CatalogoDbContext(DbContextOptions<CatalogoDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms08)
{
    public DbSet<Linea> Lineas => Set<Linea>();

    public DbSet<LineaCredito> Versiones => Set<LineaCredito>();

    public DbSet<LineaTasa> Tasas => Set<LineaTasa>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new LineaConfiguracion());
        modelBuilder.ApplyConfiguration(new LineaCreditoConfiguracion());
        modelBuilder.ApplyConfiguration(new LineaTasaConfiguracion());
    }
}
