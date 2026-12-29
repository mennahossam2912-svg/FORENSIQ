using ForensIQ.Api.Services;
using ForensIQ.Core.Entities;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>Resolved case access for one caller. Null is always reported as 404, never 403.</summary>
public sealed record CaseAccess(Case Case, WorkspaceMembership Membership, bool IsAssigned)
{
    public bool IsCreator => Case.CreatedByUserId == Membership.UserId;

    /// <summary>
    /// Case details, lifecycle, deletion and assignments are supervisor-only in Phase 4. Assigned
    /// investigators receive read access so they can review the case they were given.
    /// </summary>
    public bool CanWrite => Membership.CanSupervise;
}

/// <summary>
/// Object-level case authorization. A non-member and an investigator without an active assignment
/// (and who did not create the case) both resolve to null so the controller returns 404.
/// </summary>
public sealed class CaseAccessService
{
    private readonly AppDbContext _db;
    private readonly WorkspaceAccessService _workspaceAccess;

    public CaseAccessService(AppDbContext db, WorkspaceAccessService workspaceAccess)
    {
        _db = db;
        _workspaceAccess = workspaceAccess;
    }

    public async Task<CaseAccess?> FindReadableAsync(
        int userId,
        int caseId,
        CancellationToken cancellationToken)
    {
        var @case = await _db.Cases
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == caseId, cancellationToken)
            .ConfigureAwait(false);

        return await ResolveAsync(userId, @case, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Loads a tracked case for updates. Callers must still check <see cref="CaseAccess.CanWrite"/>.</summary>
    public async Task<CaseAccess?> FindWritableAsync(
        int userId,
        int caseId,
        CancellationToken cancellationToken)
    {
        var @case = await _db.Cases
            .FirstOrDefaultAsync(candidate => candidate.Id == caseId, cancellationToken)
            .ConfigureAwait(false);

        return await ResolveAsync(userId, @case, cancellationToken).ConfigureAwait(false);
    }

    private async Task<CaseAccess?> ResolveAsync(
        int userId,
        Case? @case,
        CancellationToken cancellationToken)
    {
        if (@case is null)
        {
            return null;
        }

        var membership = await _workspaceAccess
            .FindMembershipAsync(userId, @case.WorkspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return null;
        }

        var isAssigned = await _db.CaseAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.CaseId == @case.Id &&
                    assignment.InvestigatorId == userId &&
                    assignment.RevokedAtUtc == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (!membership.CanSupervise && !isAssigned && @case.CreatedByUserId != userId)
        {
            return null;
        }

        return new CaseAccess(@case, membership, isAssigned);
    }
}
