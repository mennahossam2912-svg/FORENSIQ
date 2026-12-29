using ForensIQ.Core.Configuration;
using ForensIQ.Tests.TestSupport;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ForensIQ.Tests.Infrastructure;

/// <summary>
/// Boots the real API pipeline for integration tests. The SQL Server readiness check is replaced
/// with a deterministic stub because Phase 1 has no schema to query and CI has no database.
/// </summary>
public sealed class ForensIQWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly bool _databaseHealthy;
    private readonly Action<IServiceCollection>? _configureServices;

    public ForensIQWebApplicationFactory(
        bool databaseHealthy = true,
        Action<IServiceCollection>? configureServices = null)
    {
        _databaseHealthy = databaseHealthy;
        _configureServices = configureServices;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.Configure<HealthCheckServiceOptions>(options =>
            {
                var retained = options.Registrations
                    .Where(registration => !registration.Tags.Contains("ready", StringComparer.Ordinal))
                    .ToList();

                options.Registrations.Clear();
                foreach (var registration in retained)
                {
                    options.Registrations.Add(registration);
                }

                options.Registrations.Add(new HealthCheckRegistration(
                    "database",
                    new StubHealthCheck(_databaseHealthy),
                    failureStatus: null,
                    tags: ["ready", "database"]));
            });

            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);

            _configureServices?.Invoke(services);
        });
    }
}
