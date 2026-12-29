using System.ComponentModel.DataAnnotations;

namespace ForensIQ.Core.Configuration;

/// <summary>
/// Edge rate limiting. Applied per client address across all non-health endpoints.
/// </summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    [Range(1, 1_000_000)]
    public int PermitLimit { get; set; } = 300;

    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;

    /// <summary>Stricter per-address limit applied to anonymous auth endpoints.</summary>
    [Range(1, 1_000)]
    public int AuthPermitLimit { get; set; } = 10;

    [Range(1, 3600)]
    public int AuthWindowSeconds { get; set; } = 60;
}
