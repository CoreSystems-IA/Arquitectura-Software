using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace July.Services.Precalificaciones.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de una base de datos.</summary>
public sealed class PrecalificacionDbContextFactory : IDesignTimeDbContextFactory<PrecalificacionDbContext>
{
    public PrecalificacionDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<PrecalificacionDbContext>()
                .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                    oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS09")
                )
                .Options
        );
}
