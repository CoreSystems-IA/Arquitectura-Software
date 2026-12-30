using July.BuildingBlocks.Core.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace July.BuildingBlocks.Persistence.Oracle;

public static class DependencyInjection
{
    /// <summary>
    /// Registra el DbContext del servicio contra Oracle. La cadena de conexión se llama como el esquema
    /// (<c>ConnectionStrings:ms06</c>); en local la inyecta Aspire y en Kubernetes llega desde Vault.
    /// </summary>
    public static IServiceCollection AddJulyOracle<TContexto>(
        this IServiceCollection servicios,
        IConfiguration configuracion,
        string esquema
    )
        where TContexto : JulyDbContext
    {
        var cadena = configuracion.GetConnectionString(esquema)
            ?? throw new InvalidOperationException($"Falta la cadena de conexión 'ConnectionStrings:{esquema}'.");

        servicios.AddDbContext<TContexto>(opciones =>
            opciones.UseOracle(cadena, oracle =>
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", esquema.ToUpperInvariant())
            )
        );
        servicios.AddScoped<IEventPublisher, PublicadorOutbox<TContexto>>();
        // Sin la etiqueta «vivo»: con la base caída el pod deja de recibir tráfico, pero no se reinicia.
        servicios.AddHealthChecks().AddCheck<SaludOracle<TContexto>>("oracle");
        return servicios;
    }

    /// <summary>Aplica las migraciones pendientes. Los hosts lo llaman solo en desarrollo.</summary>
    public static async Task MigrarAsync<TContexto>(
        this IServiceProvider servicios,
        CancellationToken cancelacion = default
    )
        where TContexto : JulyDbContext
    {
        await using var alcance = servicios.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<TContexto>();
        await contexto.Database.MigrateAsync(cancelacion).ConfigureAwait(false);
    }
}
