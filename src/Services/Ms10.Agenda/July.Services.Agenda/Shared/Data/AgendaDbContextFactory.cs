using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace July.Services.Agenda.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de una base de datos.</summary>
public sealed class AgendaDbContextFactory : IDesignTimeDbContextFactory<AgendaDbContext>
{
    public AgendaDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<AgendaDbContext>()
                .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                    oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS10")
                )
                .Options
        );
}
