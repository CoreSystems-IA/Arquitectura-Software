using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace July.Services.Conversaciones.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de una base de datos.</summary>
public sealed class ConversacionDbContextFactory : IDesignTimeDbContextFactory<ConversacionDbContext>
{
    public ConversacionDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<ConversacionDbContext>()
                .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                    oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS02")
                )
                .Options
        );
}
