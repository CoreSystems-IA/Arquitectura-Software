using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Recursos;
using July.Services.Solicitudes.Data;
using July.Services.Solicitudes.Models;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Solicitudes.Shared.Data;

/// <summary>Esquema <c>ms06</c>.</summary>
public sealed class SolicitudDbContext(DbContextOptions<SolicitudDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms06)
{
    public DbSet<SolicitudCredito> Solicitudes => Set<SolicitudCredito>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new SolicitudConfiguracion());
    }
}
