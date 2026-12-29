using ForensIQ.Api.Contracts.Search;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>
/// Global search across the caller's accessible cases, evidence, findings, analysis runs and
/// own notifications. Scoping mirrors the dashboard rule: workspace members see supervisor
/// workspaces fully; investigators only see cases they created or are assigned to.
/// </summary>
public sealed class SearchService
{
    private const int MaxLimit = 20;
    private const int MinQueryLength = 2;

    private readonly AppDbContext _db;

    public SearchService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<SearchResultsResponse> SearchAsync(
        int userId,
        SearchQuery query,
        CancellationToken cancellationToken)
    {
        var term = query.Q?.Trim() ?? string.Empty;
        var limit = Math.Clamp(query.Limit <= 0 ? 5 : query.Limit, 1, MaxLimit);

        if (term.Length < MinQueryLength)
        {
            return Empty(term);
        }

        var memberships = await _db.WorkspaceMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId && member.IsActive)
            .Select(member => new { member.WorkspaceId, member.Role })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var workspaceIds = memberships.Select(member => member.WorkspaceId).Distinct().ToArray();
        if (workspaceIds.Length == 0)
        {
            return Empty(term);
        }

        var supervisorWorkspaceIds = memberships
            .Where(member => member.Role == WorkspaceRole.Supervisor)
            .Select(member => member.WorkspaceId)
            .Distinct()
            .ToArray();

        var restricted = supervisorWorkspaceIds.Length != workspaceIds.Length;

        IQueryable<Core.Entities.Case> caseScope = _db.Cases
            .AsNoTracking()
            .Where(@case => workspaceIds.Contains(@case.WorkspaceId) && !@case.IsDeleted);

        if (restricted)
        {
            caseScope = caseScope.Where(@case =>
                supervisorWorkspaceIds.Contains(@case.WorkspaceId) ||
                @case.CreatedByUserId == userId ||
                _db.CaseAssignments.Any(assignment =>
                    assignment.CaseId == @case.Id &&
                    assignment.InvestigatorId == userId &&
                    assignment.RevokedAtUtc == null));
        }

        var caseIds = caseScope.Select(@case => @case.Id);

        var cases = await caseScope
            .Where(@case =>
                @case.CaseNumber.Contains(term) ||
                @case.Title.Contains(term) ||
                (@case.Description != null && @case.Description.Contains(term)) ||
                (@case.ReferenceNumber != null && @case.ReferenceNumber.Contains(term)))
            .OrderByDescending(@case => @case.UpdatedAtUtc)
            .Take(limit)
            .Select(@case => new CaseSearchItem(
                @case.Id,
                @case.CaseNumber,
                @case.Title,
                @case.CaseStatus,
                @case.Priority,
                @case.UpdatedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var evidence = await _db.Evidence
            .AsNoTracking()
            .Where(item =>
                !item.IsDeleted &&
                caseIds.Contains(item.CaseId) &&
                (item.FileName.Contains(term) ||
                 (item.Description != null && item.Description.Contains(term))))
            .OrderByDescending(item => item.UploadedAtUtc)
            .Take(limit)
            .Select(item => new EvidenceSearchItem(
                item.Id,
                item.CaseId,
                item.FileName,
                item.EvidenceStatus,
                item.SizeBytes,
                item.UploadedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var findings = await (
                from finding in _db.ForensicFindings.AsNoTracking()
                join investigation in _db.Investigations.AsNoTracking()
                    on finding.InvestigationId equals investigation.Id
                where caseIds.Contains(investigation.CaseId) &&
                      (finding.Title.Contains(term) || finding.Description.Contains(term))
                orderby finding.Severity descending, finding.Id descending
                select new FindingSearchItem(
                    finding.Id,
                    investigation.CaseId,
                    finding.AnalysisRunId,
                    finding.Title,
                    finding.Severity,
                    finding.VerificationStatus))
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var numericId = int.TryParse(term, out var parsed) ? parsed : (int?)null;
        var runQuery =
            from run in _db.AnalysisRuns.AsNoTracking()
            join item in _db.Evidence.AsNoTracking() on run.EvidenceId equals item.Id
            where !item.IsDeleted && caseIds.Contains(item.CaseId)
            select new { run, item };

        runQuery = runQuery.Where(pair =>
            pair.item.FileName.Contains(term) ||
            (numericId.HasValue && pair.run.Id == numericId.Value));

        var runs = await runQuery
            .OrderByDescending(pair => pair.run.Id)
            .Take(limit)
            .Select(pair => new RunSearchItem(
                pair.run.Id,
                pair.item.CaseId,
                pair.item.Id,
                pair.item.FileName,
                pair.run.AnalysisRunStatus,
                pair.run.CreatedAtUtc,
                pair.run.CompletedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var notifications = await _db.Notifications
            .AsNoTracking()
            .Where(notification =>
                notification.UserId == userId &&
                (notification.Title.Contains(term) || notification.Body.Contains(term)))
            .OrderByDescending(notification => notification.CreatedAtUtc)
            .Take(limit)
            .Select(notification => new NotificationSearchItem(
                notification.Id,
                notification.Type,
                notification.Title,
                notification.IsRead,
                notification.CreatedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new SearchResultsResponse(term, cases, evidence, findings, runs, notifications);
    }

    private static SearchResultsResponse Empty(string term) =>
        new(term, [], [], [], [], []);
}
