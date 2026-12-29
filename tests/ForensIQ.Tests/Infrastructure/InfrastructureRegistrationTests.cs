using FluentAssertions;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.DependencyInjection;
using ForensIQ.Tests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ForensIQ.Tests.Infrastructure;

public sealed class InfrastructureRegistrationTests
{
    [Fact]
    public void Registers_database_readiness_check_storage_and_clock()
    {
        using var temp = new TempDirectory();
        using var provider = BuildProvider(temp.Path);

        var healthOptions = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;
        healthOptions.Registrations.Should().Contain(registration =>
            registration.Name == "database" &&
            registration.Tags.Contains("ready", StringComparer.Ordinal));

        provider.GetRequiredService<IEvidenceStorage>().RootPath.Should().Be(Path.GetFullPath(temp.Path));
        provider.GetRequiredService<IClock>().UtcNow.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Missing_connection_string_fails_fast()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        var environment = new TestHostEnvironment();

        var action = () => services.AddInfrastructure(configuration, environment);

        action.Should().Throw<InvalidOperationException>()
            .WithMessage("*ConnectionStrings:DefaultConnection*");
    }

    [Fact]
    public void Empty_storage_root_fails_options_validation()
    {
        using var temp = new TempDirectory();
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=localhost,1433;Database=ForensIQ.Tests;User Id=sa;TrustServerCertificate=True;Connect Timeout=1",
                ["Storage:RootPath"] = string.Empty,
                ["Integrations:Volatility:Mode"] = "Mock",
                ["Integrations:Ai:Mode"] = "Mock",
            })
            .Build();

        services.AddInfrastructure(configuration, new TestHostEnvironment());

        using var provider = services.BuildServiceProvider();

        var action = () => provider.GetRequiredService<IOptions<StorageOptions>>().Value;

        action.Should().Throw<OptionsValidationException>();
    }

    [Fact]
    public void Invalid_integration_mode_configuration_fails_options_validation()
    {
        using var temp = new TempDirectory();
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=localhost,1433;Database=ForensIQ.Tests;User Id=sa;TrustServerCertificate=True;Connect Timeout=1",
                ["Storage:RootPath"] = temp.Path,
                ["Integrations:Volatility:Mode"] = "Mock",
                ["Integrations:Volatility:BaseUrl"] = "https://volatility.example.com",
                ["Integrations:Volatility:ApiKey"] = "test-key",
                ["Integrations:Ai:Mode"] = "Real",
                ["Integrations:Ai:BaseUrl"] = "http://ai.example.com",
                ["Integrations:Ai:ApiKey"] = string.Empty,
            })
            .Build();

        services.AddInfrastructure(configuration, new TestHostEnvironment());

        using var provider = services.BuildServiceProvider();

        var action = () => provider.GetRequiredService<IOptions<IntegrationsOptions>>().Value;

        action.Should().Throw<OptionsValidationException>();
    }

    private static ServiceProvider BuildProvider(string storageRoot)
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=localhost,1433;Database=ForensIQ.Tests;User Id=sa;TrustServerCertificate=True;Connect Timeout=1",
                ["Storage:RootPath"] = storageRoot,
                ["Integrations:Volatility:Mode"] = "Mock",
                ["Integrations:Ai:Mode"] = "Mock",
            })
            .Build();

        services.AddLogging();
        services.AddInfrastructure(configuration, new TestHostEnvironment());

        return services.BuildServiceProvider();
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";

        public string ApplicationName { get; set; } = "ForensIQ.Tests";

        public string ContentRootPath { get; set; } = Path.GetTempPath();

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
