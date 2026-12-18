using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Portal.Integrations.Dataverse;

internal sealed class DataverseHealthCheck(DataverseConnection connection) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (!connection.IsConfigured)
        {
            return Task.FromResult(HealthCheckResult.Degraded("Dataverse is not configured"));
        }

        try
        {
            // Reads the client state only; no call to Dataverse.
            return Task.FromResult(
                connection.IsReady
                    ? HealthCheckResult.Healthy("Dataverse connection is ready")
                    : HealthCheckResult.Unhealthy("Dataverse connection is not ready")
            );
        }
        catch (Exception error)
        {
            return Task.FromResult(
                HealthCheckResult.Unhealthy(
                    $"Dataverse connection failed with {error.GetType().Name}"
                )
            );
        }
    }
}
