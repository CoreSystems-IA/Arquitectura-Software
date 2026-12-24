using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Prospectos.Data;
using July.Services.Prospectos.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Prospectos.Shared.Data;

/// <summary>Esquema <c>ms04</c>. El modelo se cachea por proceso: el cifrador debe ser único (singleton).</summary>
public sealed class ProspectosDbContext(DbContextOptions<ProspectosDbContext> opciones, CifradorColumna cifrador)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms04)
{
    public DbSet<Prospecto> Prospectos => Set<Prospecto>();

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    )
    {
        // Índices ciegos para buscar sin descifrar.
        foreach (var entrada in ChangeTracker.Entries<Prospecto>())
        {
            if (entrada.State is EntityState.Added or EntityState.Modified)
            {
                entrada.Property(ProspectoConfiguracion.CedulaIndice).CurrentValue = Indice(entrada.Entity.Cedula);
                entrada.Property(ProspectoConfiguracion.TelefonoIndice).CurrentValue = Indice(entrada.Entity.Telefono);
            }
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Solo se guarda de forma asíncrona: así no hay un camino que omita los índices.</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new NotSupportedException();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new ProspectoConfiguracion(cifrador));
    }

    private byte[]? Indice(string? valor) => valor is null ? null : cifrador.Indice(valor);
}
