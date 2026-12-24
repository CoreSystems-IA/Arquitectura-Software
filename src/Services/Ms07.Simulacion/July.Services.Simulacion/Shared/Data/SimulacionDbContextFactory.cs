using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace July.Services.Simulaciones.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de una base de datos.</summary>
public sealed class SimulacionDbContextFactory : IDesignTimeDbContextFactory<SimulacionDbContext>
{
    public SimulacionDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<SimulacionDbContext>()
                .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                    oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS07")
                )
                .Options
        );
}
