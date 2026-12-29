using System.ComponentModel.DataAnnotations;

namespace ForensIQ.Core.Configuration;

/// <summary>
/// Browser origins allowed to call the API. Stored as a comma-separated list so that a single
/// environment variable can configure it (<c>Cors__AllowedOrigins</c>). Wildcards are rejected.
/// </summary>
public sealed class CorsSettings
{
    public const string SectionName = "Cors";

    [Required]
    [MaxLength(2048)]
    public string AllowedOrigins { get; set; } = string.Empty;

    public string[] ParseOrigins() =>
        AllowedOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
