using ForensIQ.Core.Entities;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>Resolved evidence access. Null is always reported as 404, never 403.</summary>
public sealed record EvidenceAccess(Evidence Evidence, CaseAccess CaseAccess)
{
    public bool IsUploader => Evidence.UploadedByUserId == CaseAccess.Membership.UserId;

    /// <summary>Supervisors and the uploader may change evidence; other case members may only read.</summary>
    public bool CanWrite => CaseAccess.Membership.CanSupervise || IsUploader;
}

/// <summary>
/// Object-level evidence authorization. The case is resolved first, so a non-member or an
/// unassigned investigator cannot learn whether an evidence id exists.
/// </summary>
public sealed class EvidenceAccessService
{
    private readonly AppDbContext _db;
    private readonly CaseAccessService _caseAccess;

    public EvidenceAccessService(AppDbContext db, CaseAccessService caseAccess)
    {
        _db = db;
        _caseAccess = caseAccess;
    }

    public async Task<EvidenceAccess?> FindReadableAsync(
        int userId,
        int evidenceId,
        CancellationToken cancellationToken)
    {
        var evidence = await _db.Evidence
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == evidenceId, cancellationToken)
            .ConfigureAwait(false);

        return await ResolveAsync(userId, evidence, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Loads tracked evidence for updates and deletion.</summary>
    public async Task<EvidenceAccess?> FindWritableAsync(
        int userId,
        int evidenceId,
        CancellationToken cancellationToken,
        bool includeDeleted = false)
    {
        IQueryable<Evidence> query = includeDeleted
            ? _db.Evidence.IgnoreQueryFilters()
            : _db.Evidence;

        var evidence = await query
            .FirstOrDefaultAsync(candidate => candidate.Id == evidenceId, cancellationToken)
            .ConfigureAwait(false);

        return await ResolveAsync(userId, evidence, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Finds a session together with its evidence and case access.</summary>
    public async Task<(UploadSession Session, EvidenceAccess Evidence)?> FindSessionAsync(
        int userId,
        int sessionId,
        CancellationToken cancellationToken)
    {
        var session = await _db.UploadSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return null;
        }

        var evidence = await _db.Evidence
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == session.EvidenceId, cancellationToken)
            .ConfigureAwait(false);

        var access = await ResolveAsync(userId, evidence, cancellationToken).ConfigureAwait(false);
        if (access is null || session.CreatedByUserId != userId)
        {
            return null;
        }

        return (session, access);
    }

    private async Task<EvidenceAccess?> ResolveAsync(
        int userId,
        Evidence? evidence,
        CancellationToken cancellationToken)
    {
        if (evidence is null)
        {
            return null;
        }

        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, evidence.CaseId, cancellationToken)
            .ConfigureAwait(false);

        return caseAccess is null ? null : new EvidenceAccess(evidence, caseAccess);
    }
}
