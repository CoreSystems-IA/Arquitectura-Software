using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace July.Services.Canales.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de una base de datos.</summary>
public sealed class CanalesDbContextFactory : IDesignTimeDbContextFactory<CanalesDbContext>
{
    public CanalesDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<CanalesDbContext>()
                .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                    oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS01")
                )
                .Options
        );
}
