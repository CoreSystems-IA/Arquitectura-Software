using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace July.BuildingBlocks.Persistence.Oracle;

// Propio y sin la excepción: el de serie la publica, con los datos del servidor, en la descripción.
internal sealed class SaludOracle<TContexto>(TContexto contexto) : IHealthCheck
    where TContexto : JulyDbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    ) =>
        await contexto.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("La base de datos no responde.");
}
