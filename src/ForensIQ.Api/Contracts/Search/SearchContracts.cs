using ForensIQ.Core.Enums;

namespace ForensIQ.Api.Contracts.Search;

public sealed record CaseSearchItem(
    int Id,
    string CaseNumber,
    string Title,
    CaseStatus Status,
    CasePriority Priority,
    DateTime UpdatedAtUtc);

public sealed record EvidenceSearchItem(
    int Id,
    int CaseId,
    string FileName,
    EvidenceStatus EvidenceStatus,
    long SizeBytes,
    DateTime UploadedAtUtc);

public sealed record FindingSearchItem(
    int Id,
    int CaseId,
    int? AnalysisRunId,
    string Title,
    FindingSeverity Severity,
    VerificationStatus VerificationStatus);

public sealed record RunSearchItem(
    int Id,
    int CaseId,
    int EvidenceId,
    string EvidenceFileName,
    AnalysisRunStatus Status,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc);

public sealed record NotificationSearchItem(
    int Id,
    NotificationType Type,
    string Title,
    bool IsRead,
    DateTime CreatedAtUtc);

/// <summary>Categorized global-search hits. Every category is capped server-side.</summary>
public sealed record SearchResultsResponse(
    string Query,
    IReadOnlyList<CaseSearchItem> Cases,
    IReadOnlyList<EvidenceSearchItem> Evidence,
    IReadOnlyList<FindingSearchItem> Findings,
    IReadOnlyList<RunSearchItem> Runs,
    IReadOnlyList<NotificationSearchItem> Notifications);

public sealed record SearchQuery
{
    public string? Q { get; init; }

    /// <summary>Max items per category. Clamped server-side to 20.</summary>
    public int Limit { get; init; } = 5;
}
