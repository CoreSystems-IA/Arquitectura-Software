using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Leads.Data;
using July.Services.Leads.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Leads.Shared.Data;

/// <summary>Esquema <c>ms05</c>.</summary>
public sealed class LeadsDbContext(DbContextOptions<LeadsDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms05)
{
    public DbSet<Lead> Leads => Set<Lead>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new LeadConfiguracion());
    }
}
