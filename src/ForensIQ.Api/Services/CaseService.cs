using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using ForensIQ.Api.Contracts.Cases;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>Query values accepted by the case list. Sorting is whitelisted in the service.</summary>
public sealed record CaseListFilter(
    int? WorkspaceId,
    string? Search,
    CaseStatus? Status,
    CasePriority? Priority,
    int? InvestigatorId,
    DateTime? CreatedFromUtc,
    DateTime? CreatedToUtc,
    string? Sort,
    string? Direction,
    PageRequest Page);

/// <summary>
/// Case lifecycle, detail editing and investigator assignments. Object-level checks always resolve
/// access first: non-members and unassigned investigators see 404; confirmed members without the
/// required role see 403.
/// </summary>
public sealed partial class CaseService
{
    private const string CaseEntityType = "Case";

    private static readonly Dictionary<CaseStatus, CaseStatus[]> AllowedTransitions =
        new Dictionary<CaseStatus, CaseStatus[]>
        {
            [CaseStatus.Open] = [CaseStatus.InProgress, CaseStatus.Closed, CaseStatus.Archived],
            [CaseStatus.InProgress] = [CaseStatus.UnderReview, CaseStatus.Closed, CaseStatus.Archived],
            [CaseStatus.UnderReview] = [CaseStatus.InProgress, CaseStatus.Closed, CaseStatus.Archived],
            [CaseStatus.Closed] = [CaseStatus.Archived],
            [CaseStatus.Archived] = [],
        };

    private readonly AppDbContext _db;
    private readonly WorkspaceAccessService _workspaceAccess;
    private readonly CaseAccessService _caseAccess;
    private readonly AuditService _audit;
    private readonly IClock _clock;
    private readonly ILogger<CaseService> _logger;

    public CaseService(
        AppDbContext db,
        WorkspaceAccessService workspaceAccess,
        CaseAccessService caseAccess,
        AuditService audit,
        IClock clock,
        ILogger<CaseService> logger)
    {
        _db = db;
        _workspaceAccess = workspaceAccess;
        _caseAccess = caseAccess;
        _audit = audit;
        _clock = clock;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<CaseSummaryResponse>>> ListAsync(
        int userId,
        CaseListFilter filter,
        CancellationToken cancellationToken)
    {
        var memberships = await LoadMembershipsAsync(userId, filter.WorkspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (memberships is null)
        {
            return ServiceResult<PagedResult<CaseSummaryResponse>>.Fail(CaseErrors.NotFound());
        }

        var workspaceIds = memberships.Select(membership => membership.WorkspaceId).ToArray();

        if (workspaceIds.Length == 0)
        {
            var emptyPage = filter.Page.Normalized();
            return ServiceResult<PagedResult<CaseSummaryResponse>>.Ok(
                new PagedResult<CaseSummaryResponse>([], emptyPage.Page, emptyPage.PageSize, 0));
        }

        var supervisorWorkspaceIds = memberships
            .Where(membership => membership.Role == WorkspaceRole.Supervisor)
            .Select(membership => membership.WorkspaceId)
            .ToArray();

        var query = _db.Cases
            .AsNoTracking()
            .Where(@case => workspaceIds.Contains(@case.WorkspaceId));

        if (filter.WorkspaceId is int scopedWorkspaceId)
        {
            query = query.Where(@case => @case.WorkspaceId == scopedWorkspaceId);
        }

        if (supervisorWorkspaceIds.Length != workspaceIds.Length)
        {
            query = query.Where(@case =>
                supervisorWorkspaceIds.Contains(@case.WorkspaceId) ||
                @case.CreatedByUserId == userId ||
                _db.CaseAssignments.Any(assignment =>
                    assignment.CaseId == @case.Id &&
                    assignment.InvestigatorId == userId &&
                    assignment.RevokedAtUtc == null));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            if (term.Length > 200)
            {
                term = term[..200];
            }

            query = query.Where(@case =>
                @case.Title.StartsWith(term) ||
                @case.CaseNumber.StartsWith(term) ||
                (@case.ReferenceNumber != null && @case.ReferenceNumber.StartsWith(term)));
        }

        if (filter.Status is { } status)
        {
            query = query.Where(@case => @case.CaseStatus == status);
        }

        if (filter.Priority is { } priority)
        {
            query = query.Where(@case => @case.Priority == priority);
        }

        if (filter.InvestigatorId is { } investigatorId)
        {
            query = query.Where(@case => _db.CaseAssignments.Any(assignment =>
                assignment.CaseId == @case.Id &&
                assignment.InvestigatorId == investigatorId &&
                assignment.RevokedAtUtc == null));
        }

        if (filter.CreatedFromUtc is { } createdFrom)
        {
            query = query.Where(@case => @case.CreatedAtUtc >= createdFrom);
        }

        if (filter.CreatedToUtc is { } createdTo)
        {
            query = query.Where(@case => @case.CreatedAtUtc <= createdTo);
        }

        var page = filter.Page.Normalized();
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        query = ApplySort(query, filter.Sort, filter.Direction);

        var entities = await query
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = await MapCasesAsync(entities, cancellationToken).ConfigureAwait(false);

        return ServiceResult<PagedResult<CaseSummaryResponse>>.Ok(
            new PagedResult<CaseSummaryResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<CaseDetailResponse>> GetAsync(
        int userId,
        int caseId,
        CancellationToken cancellationToken)
    {
        var access = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<CaseDetailResponse>.Fail(CaseErrors.NotFound());
        }

        var summary = (await MapCasesAsync([access.Case], cancellationToken).ConfigureAwait(false))[0];

        return ServiceResult<CaseDetailResponse>.Ok(new CaseDetailResponse(
            summary,
            AllowedTransitions[access.Case.CaseStatus].Select(status => status.ToString()).ToArray(),
            BuildPermissions(access)));
    }

    public async Task<ServiceResult<CaseDetailResponse>> CreateAsync(
        int userId,
        CreateCaseRequest request,
        CancellationToken cancellationToken)
    {
        var membership = await _workspaceAccess
            .FindMembershipAsync(userId, request.WorkspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<CaseDetailResponse>.Fail(CaseErrors.NotFound());
        }

        if (!membership.CanSupervise)
        {
            return ServiceResult<CaseDetailResponse>.Fail(CaseErrors.Forbidden());
        }

        var assigneeIds = request.AssigneeIds?.Distinct().ToArray() ?? [];

        if (assigneeIds.Length > 0)
        {
            var activeInvestigators = await _db.WorkspaceMembers
                .AsNoTracking()
                .CountAsync(
                    member =>
                        member.WorkspaceId == request.WorkspaceId &&
                        assigneeIds.Contains(member.UserId) &&
                        member.IsActive &&
                        member.Role == WorkspaceRole.Investigator,
                    cancellationToken)
                .ConfigureAwait(false);

            if (activeInvestigators != assigneeIds.Length)
            {
                return ServiceResult<CaseDetailResponse>.Fail(
                    StatusCodes.Status400BadRequest,
                    "Invalid assignee.",
                    "Every assignee must be an active Investigator in the workspace.");
            }
        }

        var now = _clock.UtcNow.UtcDateTime;
        var strategy = _db.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                _db.ChangeTracker.Clear();

                await using var transaction = await _db.Database
                    .BeginTransactionAsync(cancellationToken)
                    .ConfigureAwait(false);

                var entity = new Case
                {
                    WorkspaceId = request.WorkspaceId,
                    CaseNumber = GenerateCaseNumber(now),
                    Title = request.Title.Trim(),
                    Description = NormalizeOptional(request.Description),
                    ReferenceNumber = NormalizeOptional(request.ReferenceNumber),
                    Tags = SerializeTags(request.Tags),
                    CaseStatus = CaseStatus.Open,
                    Priority = request.Priority,
                    CreatedByUserId = userId,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                };

                _db.Cases.Add(entity);
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                foreach (var assigneeId in assigneeIds)
                {
                    _db.CaseAssignments.Add(new CaseAssignment
                    {
                        CaseId = entity.Id,
                        InvestigatorId = assigneeId,
                        AssignedByUserId = userId,
                        AssignedAtUtc = now,
                    });

                    _audit.Record(
                        AuditAction.CaseAssigned,
                        entity.WorkspaceId,
                        userId,
                        CaseEntityType,
                        entity.Id.ToString(CultureInfo.InvariantCulture),
                        new { investigatorId = assigneeId, assigned = true });
                }

                _audit.Record(
                    AuditAction.CaseCreated,
                    entity.WorkspaceId,
                    userId,
                    CaseEntityType,
                    entity.Id.ToString(CultureInfo.InvariantCulture),
                    new { caseNumber = entity.CaseNumber, priority = entity.Priority.ToString() });

                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                var summary = (await MapCasesAsync([entity], cancellationToken).ConfigureAwait(false))[0];

                return ServiceResult<CaseDetailResponse>.Ok(new CaseDetailResponse(
                    summary,
                    AllowedTransitions[entity.CaseStatus].Select(status => status.ToString()).ToArray(),
                    new CasePermissionsResponse(
                        CanEdit: true,
                        CanChangeStatus: membership.CanSupervise,
                        CanAssign: membership.CanSupervise,
                        CanDelete: membership.CanSupervise)));
            }).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return ServiceResult<CaseDetailResponse>.Fail(
                StatusCodes.Status409Conflict,
                "Case already exists.",
                "The generated case number or the reference number is already used in this workspace.");
        }
    }

    public async Task<ServiceResult<CaseDetailResponse>> UpdateAsync(
        int userId,
        int caseId,
        UpdateCaseRequest request,
        CancellationToken cancellationToken)
    {
        var access = await _caseAccess
            .FindWritableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<CaseDetailResponse>.Fail(CaseErrors.NotFound());
        }

        if (!access.CanWrite)
        {
            return ServiceResult<CaseDetailResponse>.Fail(CaseErrors.Forbidden());
        }

        var entity = access.Case;
        var now = _clock.UtcNow.UtcDateTime;
        entity.Title = request.Title.Trim();
        entity.Description = NormalizeOptional(request.Description);
        entity.ReferenceNumber = NormalizeOptional(request.ReferenceNumber);
        entity.Priority = request.Priority;
        entity.Tags = SerializeTags(request.Tags);
        entity.UpdatedAtUtc = now;

        _audit.Record(
            AuditAction.CaseUpdated,
            entity.WorkspaceId,
            userId,
            CaseEntityType,
            entity.Id.ToString(CultureInfo.InvariantCulture),
            new { priority = entity.Priority.ToString() });

        return await SaveWithConcurrencyAsync(
            entity,
            request.RowVersion,
            access,
            now,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<ServiceResult<CaseDetailResponse>> ChangeStatusAsync(
        int userId,
        int caseId,
        ChangeCaseStatusRequest request,
        CancellationToken cancellationToken)
    {
        var access = await _caseAccess
            .FindWritableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<CaseDetailResponse>.Fail(CaseErrors.NotFound());
        }

        if (!access.Membership.CanSupervise)
        {
            return ServiceResult<CaseDetailResponse>.Fail(CaseErrors.Forbidden());
        }

        var entity = access.Case;

        if (entity.CaseStatus == request.Status)
        {
            return ServiceResult<CaseDetailResponse>.Fail(
                StatusCodes.Status409Conflict,
                "Status already set.",
                $"The case is already {entity.CaseStatus}.");
        }

        if (!AllowedTransitions[entity.CaseStatus].Contains(request.Status))
        {
            return ServiceResult<CaseDetailResponse>.Fail(
                StatusCodes.Status409Conflict,
                "Invalid status transition.",
                $"A case cannot move from {entity.CaseStatus} to {request.Status}.");
        }

        var now = _clock.UtcNow.UtcDateTime;
        var previous = entity.CaseStatus;

        entity.CaseStatus = request.Status;
        entity.UpdatedAtUtc = now;

        if (request.Status == CaseStatus.Closed)
        {
            entity.ClosedAtUtc = now;
        }

        _audit.Record(
            request.Status == CaseStatus.Closed ? AuditAction.CaseClosed : AuditAction.CaseUpdated,
            entity.WorkspaceId,
            userId,
            CaseEntityType,
            entity.Id.ToString(CultureInfo.InvariantCulture),
            new { from = previous.ToString(), to = request.Status.ToString() });

        return await SaveWithConcurrencyAsync(
            entity,
            request.RowVersion,
            access,
            now,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(
        int userId,
        int caseId,
        CancellationToken cancellationToken)
    {
        var access = await _caseAccess
            .FindWritableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<bool>.Fail(CaseErrors.NotFound());
        }

        if (!access.Membership.CanSupervise)
        {
            return ServiceResult<bool>.Fail(CaseErrors.Forbidden());
        }

        var now = _clock.UtcNow.UtcDateTime;
        access.Case.IsDeleted = true;
        access.Case.DeletedAtUtc = now;
        access.Case.UpdatedAtUtc = now;

        _audit.Record(
            AuditAction.CaseDeleted,
            access.Case.WorkspaceId,
            userId,
            CaseEntityType,
            access.Case.Id.ToString(CultureInfo.InvariantCulture));

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<CaseAssigneeResponse>> AssignAsync(
        int userId,
        int caseId,
        AssignInvestigatorRequest request,
        CancellationToken cancellationToken)
    {
        var access = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<CaseAssigneeResponse>.Fail(CaseErrors.NotFound());
        }

        if (!access.Membership.CanSupervise)
        {
            return ServiceResult<CaseAssigneeResponse>.Fail(CaseErrors.Forbidden());
        }

        var target = await (
                from member in _db.WorkspaceMembers.AsNoTracking()
                join account in _db.Users.AsNoTracking() on member.UserId equals account.Id
                where member.WorkspaceId == access.Case.WorkspaceId &&
                      member.UserId == request.InvestigatorId &&
                      member.IsActive &&
                      member.Role == WorkspaceRole.Investigator
                select new { account.Id, account.Name })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (target is null)
        {
            return ServiceResult<CaseAssigneeResponse>.Fail(
                StatusCodes.Status400BadRequest,
                "Invalid investigator.",
                "The selected user is not an active Investigator in this workspace.");
        }

        var existing = await _db.CaseAssignments
            .FirstOrDefaultAsync(
                assignment =>
                    assignment.CaseId == caseId &&
                    assignment.InvestigatorId == request.InvestigatorId,
                cancellationToken)
            .ConfigureAwait(false);

        if (existing is { RevokedAtUtc: null })
        {
            return ServiceResult<CaseAssigneeResponse>.Fail(
                StatusCodes.Status409Conflict,
                "Already assigned.",
                "That investigator is already assigned to this case.");
        }

        var now = _clock.UtcNow.UtcDateTime;

        if (existing is null)
        {
            existing = new CaseAssignment
            {
                CaseId = caseId,
                InvestigatorId = request.InvestigatorId,
                AssignedByUserId = userId,
                AssignedAtUtc = now,
                Notes = NormalizeOptional(request.Notes),
            };
            _db.CaseAssignments.Add(existing);
        }
        else
        {
            existing.RevokedAtUtc = null;
            existing.AssignedByUserId = userId;
            existing.AssignedAtUtc = now;
            existing.Notes = NormalizeOptional(request.Notes);
        }

        _audit.Record(
            AuditAction.CaseAssigned,
            access.Case.WorkspaceId,
            userId,
            CaseEntityType,
            caseId.ToString(CultureInfo.InvariantCulture),
            new { investigatorId = request.InvestigatorId, assigned = true });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<CaseAssigneeResponse>.Ok(
            new CaseAssigneeResponse(target.Id, target.Name, existing.AssignedAtUtc));
    }

    public async Task<ServiceResult<bool>> UnassignAsync(
        int userId,
        int caseId,
        int investigatorId,
        CancellationToken cancellationToken)
    {
        var access = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<bool>.Fail(CaseErrors.NotFound());
        }

        if (!access.Membership.CanSupervise)
        {
            return ServiceResult<bool>.Fail(CaseErrors.Forbidden());
        }

        var assignment = await _db.CaseAssignments
            .FirstOrDefaultAsync(
                candidate =>
                    candidate.CaseId == caseId &&
                    candidate.InvestigatorId == investigatorId &&
                    candidate.RevokedAtUtc == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (assignment is null)
        {
            return ServiceResult<bool>.Fail(
                StatusCodes.Status404NotFound,
                "Assignment not found.",
                "That investigator is not actively assigned to this case.");
        }

        var now = _clock.UtcNow.UtcDateTime;
        assignment.RevokedAtUtc = now;

        _audit.Record(
            AuditAction.CaseAssigned,
            access.Case.WorkspaceId,
            userId,
            CaseEntityType,
            caseId.ToString(CultureInfo.InvariantCulture),
            new { investigatorId, assigned = false, revokedAtUtc = now });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ServiceResult<bool>.Ok(true);
    }

    internal async Task<IReadOnlyList<CaseSummaryResponse>> MapCasesAsync(
        IReadOnlyList<Case> cases,
        CancellationToken cancellationToken)
    {
        if (cases.Count == 0)
        {
            return [];
        }

        var caseIds = cases.Select(@case => @case.Id).ToArray();
        var workspaceIds = cases.Select(@case => @case.WorkspaceId).Distinct().ToArray();
        var creatorIds = cases.Select(@case => @case.CreatedByUserId).Distinct().ToArray();

        var workspaceNames = await _db.Workspaces
            .AsNoTracking()
            .Where(workspace => workspaceIds.Contains(workspace.Id))
            .ToDictionaryAsync(workspace => workspace.Id, workspace => workspace.Name, cancellationToken)
            .ConfigureAwait(false);

        var creatorNames = await _db.Users
            .AsNoTracking()
            .Where(user => creatorIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
            .ConfigureAwait(false);

        var assignments = await (
                from assignment in _db.CaseAssignments.AsNoTracking()
                join account in _db.Users.AsNoTracking() on assignment.InvestigatorId equals account.Id
                where caseIds.Contains(assignment.CaseId) && assignment.RevokedAtUtc == null
                orderby account.Name, account.Id
                select new
                {
                    assignment.CaseId,
                    account.Id,
                    account.Name,
                    assignment.AssignedAtUtc,
                })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var assigneesByCase = assignments
            .GroupBy(assignment => assignment.CaseId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<CaseAssigneeResponse>)group
                    .Select(assignment => new CaseAssigneeResponse(
                        assignment.Id,
                        assignment.Name,
                        assignment.AssignedAtUtc))
                    .ToArray());

        return cases
            .Select(@case => new CaseSummaryResponse(
                @case.Id,
                @case.CaseNumber,
                @case.Title,
                @case.Description,
                @case.WorkspaceId,
                workspaceNames.GetValueOrDefault(@case.WorkspaceId, string.Empty),
                @case.CaseStatus,
                @case.Priority,
                @case.ReferenceNumber,
                ParseTags(@case.Tags),
                @case.CreatedByUserId,
                creatorNames.GetValueOrDefault(@case.CreatedByUserId, string.Empty),
                assigneesByCase.GetValueOrDefault(@case.Id, []),
                @case.CreatedAtUtc,
                @case.UpdatedAtUtc,
                @case.ClosedAtUtc,
                Convert.ToBase64String(@case.RowVersion)))
            .ToArray();
    }

    internal static IReadOnlyList<string> ParseTags(string? tagsJson)
    {
        if (string.IsNullOrWhiteSpace(tagsJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(tagsJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async Task<IReadOnlyList<WorkspaceMembership>?> LoadMembershipsAsync(
        int userId,
        int? workspaceId,
        CancellationToken cancellationToken)
    {
        var memberships = await _db.WorkspaceMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId && member.IsActive)
            .Select(member => new { member.WorkspaceId, member.Role })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (workspaceId is int scopedWorkspaceId)
        {
            var scoped = memberships.FirstOrDefault(member => member.WorkspaceId == scopedWorkspaceId);

            if (scoped is null)
            {
                return null;
            }

            return [new WorkspaceMembership(scoped.WorkspaceId, userId, scoped.Role, false)];
        }

        return memberships
            .Select(member => new WorkspaceMembership(member.WorkspaceId, userId, member.Role, false))
            .ToArray();
    }

    private async Task<ServiceResult<CaseDetailResponse>> SaveWithConcurrencyAsync(
        Case entity,
        string rowVersion,
        CaseAccess access,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (!Convert.TryFromBase64String(
                rowVersion,
                new byte[64],
                out var written) ||
            written != 8)
        {
            return ServiceResult<CaseDetailResponse>.Fail(
                StatusCodes.Status400BadRequest,
                "Invalid concurrency token.",
                "Reload the case and try again.");
        }

        var bytes = Convert.FromBase64String(rowVersion);
        _db.Entry(entity).Property(candidate => candidate.RowVersion).OriginalValue = bytes;

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<CaseDetailResponse>.Fail(
                StatusCodes.Status409Conflict,
                "Case changed by someone else.",
                "Reload the case to see the latest version before saving again.");
        }

        var summary = (await MapCasesAsync([entity], cancellationToken).ConfigureAwait(false))[0];
        var membership = access.Membership;

        return ServiceResult<CaseDetailResponse>.Ok(new CaseDetailResponse(
            summary,
            AllowedTransitions[entity.CaseStatus].Select(status => status.ToString()).ToArray(),
            new CasePermissionsResponse(
                CanEdit: membership.CanSupervise,
                CanChangeStatus: membership.CanSupervise,
                CanAssign: membership.CanSupervise,
                CanDelete: membership.CanSupervise)));
    }

    private static CasePermissionsResponse BuildPermissions(CaseAccess access) =>
        new(
            CanEdit: access.CanWrite,
            CanChangeStatus: access.Membership.CanSupervise,
            CanAssign: access.Membership.CanSupervise,
            CanDelete: access.Membership.CanSupervise);

    private static IQueryable<Case> ApplySort(
        IQueryable<Case> query,
        string? sort,
        string? direction)
    {
        var descending = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);

        return sort?.Trim().ToLowerInvariant() switch
        {
            "title" when descending => query.OrderByDescending(@case => @case.Title).ThenBy(@case => @case.Id),
            "title" => query.OrderBy(@case => @case.Title).ThenBy(@case => @case.Id),
            "created" when descending => query.OrderByDescending(@case => @case.CreatedAtUtc).ThenByDescending(@case => @case.Id),
            "created" => query.OrderBy(@case => @case.CreatedAtUtc).ThenBy(@case => @case.Id),
            "status" when descending => query.OrderByDescending(@case => StatusOrder(@case.CaseStatus)).ThenByDescending(@case => @case.Id),
            "status" => query.OrderBy(@case => StatusOrder(@case.CaseStatus)).ThenBy(@case => @case.Id),
            "updated" when descending => query.OrderByDescending(@case => @case.UpdatedAtUtc).ThenByDescending(@case => @case.Id),
            _ => query.OrderByDescending(@case => @case.UpdatedAtUtc).ThenByDescending(@case => @case.Id),
        };
    }

    private static int StatusOrder(CaseStatus status) => status switch
    {
        CaseStatus.Open => 0,
        CaseStatus.InProgress => 1,
        CaseStatus.UnderReview => 2,
        CaseStatus.Closed => 3,
        CaseStatus.Archived => 4,
        _ => 5,
    };

    private static string GenerateCaseNumber(DateTime now) =>
        $"CASE-{now:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(4))}";

    private static string? SerializeTags(IReadOnlyList<string>? tags)
    {
        if (tags is null || tags.Count == 0)
        {
            return null;
        }

        var normalized = tags
            .Select(tag => tag.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return JsonSerializer.Serialize(normalized);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}

internal static class CaseErrors
{
    internal static ServiceError NotFound() => new(
        StatusCodes.Status404NotFound,
        "Case not found.",
        "The case does not exist or you do not have access to it.");

    internal static ServiceError Forbidden() => new(
        StatusCodes.Status403Forbidden,
        "Insufficient permissions.",
        "Only workspace supervisors can perform this action.");
}
