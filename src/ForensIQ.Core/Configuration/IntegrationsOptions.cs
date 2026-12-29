using System.ComponentModel.DataAnnotations;

namespace ForensIQ.Core.Configuration;

/// <summary>
/// Configuration-only switch between mocked and real Volatility / AI integrations.
/// </summary>
public sealed class IntegrationsOptions
{
    public const string SectionName = "Integrations";

    public IntegrationEndpointOptions Volatility { get; set; } = new();

    public IntegrationEndpointOptions Ai { get; set; } = new();
}

public enum IntegrationMode
{
    Mock = 0,
    Real = 1,
}

public sealed class IntegrationEndpointOptions
{
    public IntegrationMode Mode { get; set; } = IntegrationMode.Mock;

    [MaxLength(100)]
    public string Provider { get; set; } = "Mock";

    [MaxLength(100)]
    public string Model { get; set; } = "mock-correlator-v1";

    [MaxLength(2048)]
    public string? BaseUrl { get; set; }

    [MaxLength(512)]
    public string? ApiKey { get; set; }
}
