using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Configuration;
using ForensIQ.Infrastructure.Email;
using ForensIQ.Infrastructure.HealthChecks;
using ForensIQ.Infrastructure.Integrations;
using ForensIQ.Infrastructure.Persistence;
using ForensIQ.Infrastructure.Storage;
using ForensIQ.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ForensIQ.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment hostEnvironment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(hostEnvironment);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required. Provide it through user secrets or the " +
                "ConnectionStrings__DefaultConnection environment variable (see .env.example).");
        }

        services.AddDbContextPool<AppDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                sqlOptions.CommandTimeout(60);
            });
        });

        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidator>();

        services.AddOptions<IntegrationsOptions>()
            .Bind(configuration.GetSection(IntegrationsOptions.SectionName))
            .ValidateOnStart();

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<IntegrationsOptions>, IntegrationsOptionsValidator>();

        services.AddSingleton<IEmailSender, FileEmailDropSender>();

        services.AddSingleton<IClock, SystemClock>();

        // Integration implementations are selected only by configuration; the Real modes fail closed
        // rather than silently falling back to a mock when a deployment sets an unimplemented provider.
        services.AddSingleton<IVolatilityRunner>(serviceProvider =>
        {
            var mode = serviceProvider.GetRequiredService<IOptions<IntegrationsOptions>>().Value.Volatility.Mode;
            return mode == IntegrationMode.Mock
                ? new MockVolatilityRunner()
                : new UnsupportedVolatilityRunner();
        });

        services.AddSingleton<IAiCorrelationProvider>(serviceProvider =>
        {
            var mode = serviceProvider.GetRequiredService<IOptions<IntegrationsOptions>>().Value.Ai.Mode;
            return mode == IntegrationMode.Mock
                ? new MockAiCorrelationProvider()
                : new UnsupportedAiCorrelationProvider();
        });

        services.AddSingleton<IEvidenceStorage>(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<StorageOptions>>().Value;
            var root = Path.IsPathRooted(options.RootPath)
                ? options.RootPath
                : Path.Combine(hostEnvironment.ContentRootPath, options.RootPath);

            return new LocalEvidenceStorage(root);
        });

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>(
                name: "database",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready", "database"],
                timeout: TimeSpan.FromSeconds(10));

        return services;
    }
}
