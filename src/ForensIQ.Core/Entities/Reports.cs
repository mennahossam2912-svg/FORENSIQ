using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>A technical or executive report. Regeneration creates a new immutable version.</summary>
public sealed class Report : Entity
{
    public int InvestigationId { get; set; }

    public ReportType ReportType { get; set; }

    public string Title { get; set; } = string.Empty;

    public ReportStatus ReportStatus { get; set; }

    public int GeneratedByUserId { get; set; }

    public DateTime GeneratedAtUtc { get; set; }

    public int? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    public string? ReviewNote { get; set; }

    public int LatestVersionNumber { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

/// <summary>Immutable snapshot of one generated PDF plus the data it was generated from.</summary>
public sealed class ReportVersion : Entity
{
    public int ReportId { get; set; }

    public int VersionNumber { get; set; }

    public ReportStatus ReportStatus { get; set; }

    public string StoragePath { get; set; } = string.Empty;

    public string Sha256 { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public string SnapshotJson { get; set; } = "{}";

    public string SchemaVersion { get; set; } = string.Empty;

    public int GeneratedByUserId { get; set; }

    public DateTime GeneratedAtUtc { get; set; }
}

/// <summary>Junction recording which findings were included in one immutable report version.</summary>
public sealed class ReportFinding : Entity
{
    public int ReportVersionId { get; set; }

    public int ForensicFindingId { get; set; }

    public bool IsIncluded { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
}
