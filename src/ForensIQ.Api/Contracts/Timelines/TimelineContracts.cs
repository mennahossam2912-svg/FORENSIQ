namespace ForensIQ.Api.Contracts.Timelines;

/// <summary>One chronological event on a case timeline. Type is the numeric TimelineEventType value.</summary>
public sealed record TimelineEventItemResponse(
    long Id,
    int Type,
    DateTime OccurredAtUtc,
    string Title,
    string Description,
    bool IsSuspicious,
    string? AttackTechniqueId,
    string? EvidenceReference,
    int? ForensicFindingId);

/// <summary>
/// The generated timeline for a case. TimelineId/Version/GeneratedAtUtc are null when the case
/// has no investigation timeline yet; Events is then empty rather than an error.
/// </summary>
public sealed record CaseTimelineResponse(
    int? TimelineId,
    string? Version,
    DateTime? GeneratedAtUtc,
    IReadOnlyList<TimelineEventItemResponse> Events);
