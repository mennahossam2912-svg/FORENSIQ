using System.Globalization;
using ForensIQ.Api.Contracts.Cases;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Pagination;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>
/// Read-only projections of the append-only audit log. History endpoints never accept a workspace
/// or case the caller cannot already read: an unresolved object is reported as 404.
/// </summary>
public sealed class HistoryService
{
    internal const string CaseEntityType = "Case";

    private readonly AppDbContext _db;
    private readonly WorkspaceAccessService _workspaceAccess;
    private readonly CaseAccessService _caseAccess;

    public HistoryService(
        AppDbContext db,
        WorkspaceAccessService workspaceAccess,
        CaseAccessService caseAccess)
    {
        _db = db;
        _workspaceAccess = workspaceAccess;
        _caseAccess = caseAccess;
    }

    public async Task<ServiceResult<PagedResult<CaseHistoryItemResponse>>> GetCaseHistoryAsync(
        int userId,
        int caseId,
        CaseHistoryQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var access = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<PagedResult<CaseHistoryItemResponse>>.Fail(CaseErrors.NotFound());
        }

        var page = Normalize(query.Page, query.PageSize);
        var entityId = caseId.ToString(CultureInfo.InvariantCulture);

        var logs = _db.AuditLogs
            .AsNoTracking()
            .Where(log =>
                log.WorkspaceId == access.Case.WorkspaceId &&
                log.EntityType == CaseEntityType &&
                log.EntityId == entityId);

        if (query.Action is { } action)
        {
            logs = logs.Where(log => log.AuditAction == action);
        }

        var total = await logs.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await logs
            .OrderByDescending(log => log.CreatedAtUtc)
            .ThenByDescending(log => log.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(log => new
            {
                log.Id,
                log.AuditAction,
                log.UserId,
                log.DetailsJson,
                log.CreatedAtUtc,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var actorNames = await LoadActorNamesAsync(
                rows.Select(row => row.UserId),
                cancellationToken)
            .ConfigureAwait(false);

        var items = rows
            .Select(row => new CaseHistoryItemResponse(
                row.Id,
                row.AuditAction.ToString(),
                row.UserId,
                row.UserId is int actorId ? actorNames.GetValueOrDefault(actorId) : null,
                row.DetailsJson,
                row.CreatedAtUtc))
            .ToArray();

        return ServiceResult<PagedResult<CaseHistoryItemResponse>>.Ok(
            new PagedResult<CaseHistoryItemResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<PagedResult<WorkspaceHistoryItemResponse>>> GetWorkspaceHistoryAsync(
        int userId,
        int workspaceId,
        WorkspaceHistoryQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var membership = await _workspaceAccess
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<PagedResult<WorkspaceHistoryItemResponse>>.Fail(
                WorkspaceErrors.NotFound());
        }

        var page = Normalize(query.Page, query.PageSize);

        var logs = _db.AuditLogs
            .AsNoTracking()
            .Where(log => log.WorkspaceId == workspaceId);

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var entityType = query.EntityType.Trim();
            logs = logs.Where(log => log.EntityType == entityType);
        }

        if (query.Action is { } action)
        {
            logs = logs.Where(log => log.AuditAction == action);
        }

        var total = await logs.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await logs
            .OrderByDescending(log => log.CreatedAtUtc)
            .ThenByDescending(log => log.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(log => new
            {
                log.Id,
                log.AuditAction,
                log.UserId,
                log.EntityType,
                log.EntityId,
                log.DetailsJson,
                log.CreatedAtUtc,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var actorNames = await LoadActorNamesAsync(
                rows.Select(row => row.UserId),
                cancellationToken)
            .ConfigureAwait(false);

        var items = rows
            .Select(row => new WorkspaceHistoryItemResponse(
                row.Id,
                row.AuditAction.ToString(),
                row.UserId,
                row.UserId is int actorId ? actorNames.GetValueOrDefault(actorId) : null,
                row.EntityType,
                row.EntityId,
                row.DetailsJson,
                row.CreatedAtUtc))
            .ToArray();

        return ServiceResult<PagedResult<WorkspaceHistoryItemResponse>>.Ok(
            new PagedResult<WorkspaceHistoryItemResponse>(items, page.Page, page.PageSize, total));
    }

    private async Task<Dictionary<int, string>> LoadActorNamesAsync(
        IEnumerable<int?> actorIds,
        CancellationToken cancellationToken)
    {
        var ids = actorIds
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();

        if (ids.Length == 0)
        {
            return [];
        }

        return await _db.Users
            .AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
            .ConfigureAwait(false);
    }

    private static PageRequest Normalize(int page, int pageSize) =>
        new PageRequest { Page = page, PageSize = pageSize }.Normalized();
}
