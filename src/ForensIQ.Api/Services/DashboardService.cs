using System.Globalization;
using ForensIQ.Api.Contracts.Cases;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>
/// Dashboard aggregates for the caller only. Investigators see counts for the cases assigned to
/// them; supervisors see every case in the workspaces they supervise. Metrics whose backend
/// arrives in a later phase are reported as unavailable instead of returning fabricated zeros.
/// </summary>
public sealed class DashboardService
{
    private const int RecentCaseCount = 5;
    private const int RecentActivityCount = 10;
    private const int ActivityWindowDays = 7;

    private static readonly string[] UnavailableMetrics =
        ["evidence", "analysisRuns", "findings", "reports"];

    private readonly AppDbContext _db;
    private readonly CaseService _caseService;
    private readonly IClock _clock;

    public DashboardService(AppDbContext db, CaseService caseService, IClock clock)
    {
        _db = db;
        _caseService = caseService;
        _clock = clock;
    }

    public async Task<DashboardSummaryResponse> GetSummaryAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var memberships = await _db.WorkspaceMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId && member.IsActive)
            .Select(member => new { member.WorkspaceId, member.Role })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var workspaceIds = memberships
            .Select(member => member.WorkspaceId)
            .Distinct()
            .ToArray();

        if (workspaceIds.Length == 0)
        {
            return new DashboardSummaryResponse(
                0,
                0,
                0,
                [],
                [],
                [],
                [],
                [],
                UnavailableMetrics);
        }

        var supervisorWorkspaceIds = memberships
            .Where(member => member.Role == WorkspaceRole.Supervisor)
            .Select(member => member.WorkspaceId)
            .Distinct()
            .ToArray();

        var restricted = supervisorWorkspaceIds.Length != workspaceIds.Length;

        var cases = _db.Cases
            .AsNoTracking()
            .Where(@case => workspaceIds.Contains(@case.WorkspaceId));

        if (restricted)
        {
            cases = cases.Where(@case =>
                supervisorWorkspaceIds.Contains(@case.WorkspaceId) ||
                @case.CreatedByUserId == userId ||
                _db.CaseAssignments.Any(assignment =>
                    assignment.CaseId == @case.Id &&
                    assignment.InvestigatorId == userId &&
                    assignment.RevokedAtUtc == null));
        }

        var totalCases = await cases.CountAsync(cancellationToken).ConfigureAwait(false);
        var activeCases = await cases
            .CountAsync(
                @case =>
                    @case.CaseStatus != CaseStatus.Closed &&
                    @case.CaseStatus != CaseStatus.Archived,
                cancellationToken)
            .ConfigureAwait(false);

        var statusCounts = await cases
            .GroupBy(@case => @case.CaseStatus)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var priorityCounts = await cases
            .GroupBy(@case => @case.Priority)
            .Select(group => new { Priority = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var recentCaseEntities = await cases
            .OrderByDescending(@case => @case.UpdatedAtUtc)
            .ThenByDescending(@case => @case.Id)
            .Take(RecentCaseCount)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var recentCases = await _caseService
            .MapCasesAsync(recentCaseEntities, cancellationToken)
            .ConfigureAwait(false);

        var accessibleCaseIdStrings = restricted
            ? (await cases
                    .Select(@case => @case.Id)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false))
                .Select(id => id.ToString(CultureInfo.InvariantCulture))
                .ToArray()
            : [];

        var activity = _db.AuditLogs
            .AsNoTracking()
            .Where(log => log.WorkspaceId.HasValue && workspaceIds.Contains(log.WorkspaceId.Value));

        if (restricted)
        {
            activity = activity.Where(log =>
                log.UserId == userId ||
                (log.EntityType == HistoryService.CaseEntityType &&
                 log.EntityId != null &&
                 accessibleCaseIdStrings.Contains(log.EntityId)));
        }

        var now = _clock.UtcNow.UtcDateTime;
        var windowStart = now.Date.AddDays(-(ActivityWindowDays - 1));

        var activityRows = await activity
            .OrderByDescending(log => log.CreatedAtUtc)
            .ThenByDescending(log => log.Id)
            .Take(RecentActivityCount)
            .Select(log => new
            {
                log.Id,
                log.AuditAction,
                log.UserId,
                log.EntityType,
                log.EntityId,
                log.CreatedAtUtc,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var actorIds = activityRows
            .Where(row => row.UserId.HasValue)
            .Select(row => row.UserId!.Value)
            .Distinct()
            .ToArray();

        var actorNames = actorIds.Length == 0
            ? new Dictionary<int, string>()
            : await _db.Users
                .AsNoTracking()
                .Where(user => actorIds.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
                .ConfigureAwait(false);

        var recentActivity = activityRows
            .Select(row => new DashboardActivityItemResponse(
                row.Id,
                row.AuditAction.ToString(),
                row.UserId,
                row.UserId is int actorId ? actorNames.GetValueOrDefault(actorId) : null,
                row.EntityType,
                row.EntityId,
                row.CreatedAtUtc))
            .ToArray();

        var activityTimestamps = await activity
            .Where(log => log.CreatedAtUtc >= windowStart)
            .Select(log => log.CreatedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var byDay = activityTimestamps
            .GroupBy(timestamp => timestamp.Date)
            .ToDictionary(group => group.Key, group => group.Count());

        var activityByDay = Enumerable
            .Range(0, ActivityWindowDays)
            .Select(offset => windowStart.AddDays(offset))
            .Select(day => new DashboardActivityDayResponse(
                DateTime.SpecifyKind(day, DateTimeKind.Utc),
                byDay.GetValueOrDefault(day)))
            .ToArray();

        return new DashboardSummaryResponse(
            workspaceIds.Length,
            totalCases,
            activeCases,
            BuildCounts<CaseStatus>(statusCounts.Select(row => (row.Status, row.Count))),
            BuildCounts<CasePriority>(priorityCounts.Select(row => (row.Priority, row.Count))),
            recentCases,
            recentActivity,
            activityByDay,
            UnavailableMetrics);
    }

    private static DashboardCountResponse[] BuildCounts<TEnum>(
        IEnumerable<(TEnum Key, int Count)> counts)
        where TEnum : struct, Enum
    {
        var lookup = counts.ToDictionary(row => row.Key, row => row.Count);

        return Enum.GetValues<TEnum>()
            .Select(value => new DashboardCountResponse(value.ToString(), lookup.GetValueOrDefault(value)))
            .ToArray();
    }
}
