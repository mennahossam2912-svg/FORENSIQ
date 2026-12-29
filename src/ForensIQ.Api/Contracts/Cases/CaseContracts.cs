using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;

namespace ForensIQ.Api.Contracts.Cases;

public sealed record CreateCaseRequest(
    int WorkspaceId,
    string Title,
    string? Description,
    string? ReferenceNumber,
    CasePriority Priority,
    IReadOnlyList<string>? Tags,
    IReadOnlyList<int>? AssigneeIds);

/// <summary>
/// Full case edit. <see cref="RowVersion"/> is the base64 concurrency token returned by the API;
/// a stale value produces 409 so the UI can show the "changed by someone else" dialog.
/// </summary>
public sealed record UpdateCaseRequest(
    string Title,
    string? Description,
    string? ReferenceNumber,
    CasePriority Priority,
    IReadOnlyList<string>? Tags,
    string RowVersion);

public sealed record ChangeCaseStatusRequest(CaseStatus Status, string RowVersion);

public sealed record AssignInvestigatorRequest(int InvestigatorId, string? Notes);

public sealed record CaseAssigneeResponse(int UserId, string Name, DateTime AssignedAtUtc);

public sealed record CaseSummaryResponse(
    int Id,
    string CaseNumber,
    string Title,
    string? Description,
    int WorkspaceId,
    string WorkspaceName,
    CaseStatus Status,
    CasePriority Priority,
    string? ReferenceNumber,
    IReadOnlyList<string> Tags,
    int CreatedByUserId,
    string CreatedByName,
    IReadOnlyList<CaseAssigneeResponse> AssignedInvestigators,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime? ClosedAtUtc,
    string RowVersion);

public sealed record CasePermissionsResponse(
    bool CanEdit,
    bool CanChangeStatus,
    bool CanAssign,
    bool CanDelete);

public sealed record CaseDetailResponse(
    CaseSummaryResponse Case,
    IReadOnlyList<string> AvailableTransitions,
    CasePermissionsResponse Permissions);

public sealed record CaseHistoryItemResponse(
    long Id,
    string Action,
    int? ActorUserId,
    string? ActorName,
    string? DetailsJson,
    DateTime CreatedAtUtc);

public sealed record WorkspaceHistoryItemResponse(
    long Id,
    string Action,
    int? ActorUserId,
    string? ActorName,
    string EntityType,
    string? EntityId,
    string? DetailsJson,
    DateTime CreatedAtUtc);

public sealed record DashboardCountResponse(string Key, int Count);

public sealed record DashboardActivityItemResponse(
    long Id,
    string Action,
    int? ActorUserId,
    string? ActorName,
    string? EntityType,
    string? EntityId,
    DateTime CreatedAtUtc);

public sealed record DashboardActivityDayResponse(DateTime DateUtc, int Count);

public sealed record DashboardSummaryResponse(
    int WorkspaceCount,
    int TotalCases,
    int ActiveCases,
    IReadOnlyList<DashboardCountResponse> CasesByStatus,
    IReadOnlyList<DashboardCountResponse> CasesByPriority,
    IReadOnlyList<CaseSummaryResponse> RecentCases,
    IReadOnlyList<DashboardActivityItemResponse> RecentActivity,
    IReadOnlyList<DashboardActivityDayResponse> ActivityByDay,
    IReadOnlyList<string> UnavailableMetrics);

/// <summary>Query string accepted by the paginated case list.</summary>
public sealed record CaseListQuery
{
    public int? WorkspaceId { get; init; }

    public string? Search { get; init; }

    public CaseStatus? Status { get; init; }

    public CasePriority? Priority { get; init; }

    public int? InvestigatorId { get; init; }

    public DateTime? CreatedFromUtc { get; init; }

    public DateTime? CreatedToUtc { get; init; }

    public string? Sort { get; init; }

    public string? Direction { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = PageRequest.DefaultPageSize;
}

/// <summary>Query string accepted by the case history endpoint.</summary>
public sealed record CaseHistoryQuery
{
    public AuditAction? Action { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = PageRequest.DefaultPageSize;
}

/// <summary>Query string accepted by the workspace change-log endpoint.</summary>
public sealed record WorkspaceHistoryQuery
{
    public string? EntityType { get; init; }

    public AuditAction? Action { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = PageRequest.DefaultPageSize;
}
