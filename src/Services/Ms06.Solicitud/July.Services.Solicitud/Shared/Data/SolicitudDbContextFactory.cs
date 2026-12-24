using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace July.Services.Solicitudes.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de una base de datos.</summary>
public sealed class SolicitudDbContextFactory : IDesignTimeDbContextFactory<SolicitudDbContext>
{
    public SolicitudDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<SolicitudDbContext>()
                .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                    oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS06")
                )
                .Options
        );
}
