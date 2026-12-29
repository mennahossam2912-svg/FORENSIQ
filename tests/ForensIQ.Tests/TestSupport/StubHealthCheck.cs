using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ForensIQ.Tests.TestSupport;

internal sealed class StubHealthCheck : IHealthCheck
{
    private readonly bool _healthy;

    public StubHealthCheck(bool healthy)
    {
        _healthy = healthy;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_healthy
            ? HealthCheckResult.Healthy("Stub check is healthy.")
            : HealthCheckResult.Unhealthy("Stub check is unhealthy."));
    }
}
