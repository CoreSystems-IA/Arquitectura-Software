using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace July.Services.Notificaciones.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de una base de datos.</summary>
public sealed class NotificacionesDbContextFactory : IDesignTimeDbContextFactory<NotificacionesDbContext>
{
    public NotificacionesDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<NotificacionesDbContext>()
                .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                    oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS13")
                )
                .Options
        );
}
