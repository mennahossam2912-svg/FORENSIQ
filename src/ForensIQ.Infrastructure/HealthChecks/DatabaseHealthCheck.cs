using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ForensIQ.Infrastructure.HealthChecks;

/// <summary>
/// Readiness check for SQL Server connectivity. Failure messages deliberately exclude connection
/// details so health responses cannot leak infrastructure information.
/// </summary>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly AppDbContext _dbContext;

    public DatabaseHealthCheck(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            var connected = await _dbContext.Database
                .CanConnectAsync(cancellationToken)
                .ConfigureAwait(false);

            return connected
                ? HealthCheckResult.Healthy("Database connection succeeded.")
                : new HealthCheckResult(context.Registration.FailureStatus, "Database connection failed.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new HealthCheckResult(
                context.Registration.FailureStatus,
                "Database connection failed.");
        }
    }
}
