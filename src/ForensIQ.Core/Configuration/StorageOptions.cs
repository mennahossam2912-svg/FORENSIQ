using System.ComponentModel.DataAnnotations;

namespace ForensIQ.Core.Configuration;

/// <summary>
/// Evidence storage root and upload limits. Relative paths are resolved against the content root.
/// The root must live outside any web-served directory.
/// </summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public const long DefaultMaxFileSizeBytes = 2L * 1024 * 1024 * 1024;
    public const int DefaultMaxChunkSizeBytes = 8 * 1024 * 1024;
    public const int DefaultSessionTtlHours = 24;
    public const int DefaultSweepIntervalSeconds = 300;
    public const string DefaultAllowedExtensions = ".raw,.vmem,.dmp,.mem";

    [Required]
    [MaxLength(1024)]
    public string RootPath { get; set; } = string.Empty;

    /// <summary>Absolute upper bound for one uploaded dump. This is a safety quota, not billing.</summary>
    [Range(1, long.MaxValue)]
    public long MaxFileSizeBytes { get; set; } = DefaultMaxFileSizeBytes;

    /// <summary>Largest single multipart chunk accepted by the API.</summary>
    [Range(1, int.MaxValue)]
    public int MaxChunkSizeBytes { get; set; } = DefaultMaxChunkSizeBytes;

    /// <summary>Unfinished sessions expire after this many hours.</summary>
    [Range(1, 24 * 30)]
    public int SessionTtlHours { get; set; } = DefaultSessionTtlHours;

    /// <summary>Comma-separated allow-list. Every entry must start with a dot.</summary>
    [Required]
    [MaxLength(200)]
    public string AllowedExtensions { get; set; } = DefaultAllowedExtensions;

    /// <summary>Period of the in-process raw-dump/expired-upload sweep.</summary>
    [Range(1, 86_400)]
    public int SweepIntervalSeconds { get; set; } = DefaultSweepIntervalSeconds;

    /// <summary>Allows tests and constrained deployments to stop the background worker.</summary>
    public bool SweepEnabled { get; set; } = true;

    /// <summary>Normalized, lower-case extensions including the leading dot.</summary>
    public IReadOnlyList<string> ParseAllowedExtensions() =>
        AllowedExtensions
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(extension => extension.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
}
