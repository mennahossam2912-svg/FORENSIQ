using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>Incident timeline attached one-to-one to an investigation.</summary>
public sealed class Timeline : Entity
{
    public int InvestigationId { get; set; }

    public string Version { get; set; } = string.Empty;

    public int? CreatedByUserId { get; set; }

    public DateTime GeneratedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Chronological event. Append-only, high-volume log table; suspicious events are highlighted in the UI.
/// </summary>
public sealed class TimelineEvent : LongEntity
{
    public int TimelineId { get; set; }

    public int? ForensicFindingId { get; set; }

    public TimelineEventType TimelineEventType { get; set; }

    public DateTime OccurredAtUtc { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool IsSuspicious { get; set; }

    public string? AttackTechniqueId { get; set; }

    public string? EvidenceReference { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
