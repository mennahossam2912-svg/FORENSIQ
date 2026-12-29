using ForensIQ.Core.Abstractions;
using ForensIQ.Api.Contracts.Findings;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>
/// Case-scoped finding queries and the human review workflow (confirm / false positive /
/// reopen). Review writes are audited; AI output never sets VerificationStatus itself.
/// </summary>
public sealed class FindingService
{
    private readonly AppDbContext _db;
    private readonly CaseAccessService _caseAccess;
    private readonly AuditService _audit;
    private readonly IClock _clock;

    public FindingService(
        AppDbContext db,
        CaseAccessService caseAccess,
        AuditService audit,
        IClock clock)
    {
        _db = db;
        _caseAccess = caseAccess;
        _audit = audit;
        _clock = clock;
    }

    public async Task<ServiceResult<PagedResult<CaseFindingResponse>>> ListForCaseAsync(
        int userId,
        int caseId,
        CaseFindingListQuery query,
        CancellationToken cancellationToken)
    {
        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<PagedResult<CaseFindingResponse>>.Fail(NotFound());
        }

        var investigationIds = _db.Investigations
            .AsNoTracking()
            .Where(investigation => investigation.CaseId == caseId)
            .Select(investigation => investigation.Id);

        IQueryable<ForensicFinding> findings = _db.ForensicFindings
            .AsNoTracking()
            .Where(finding => investigationIds.Contains(finding.InvestigationId));

        if (query.VerificationStatus is { } status)
        {
            findings = findings.Where(finding => finding.VerificationStatus == (VerificationStatus)status);
        }

        if (query.Severity is { } severity)
        {
            findings = findings.Where(finding => finding.Severity == (FindingSeverity)severity);
        }

        if (query.AnalysisRunId is { } runId)
        {
            findings = findings.Where(finding => finding.AnalysisRunId == runId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            findings = findings.Where(finding =>
                finding.Title.Contains(term) || finding.Description.Contains(term));
        }

        var page = new PageRequest { Page = query.Page, PageSize = query.PageSize }.Normalized();
        var total = await findings.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await findings
            .OrderByDescending(finding => finding.RiskScore)
            .ThenByDescending(finding => finding.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var runIds = rows
            .Where(finding => finding.AnalysisRunId.HasValue)
            .Select(finding => finding.AnalysisRunId!.Value)
            .Distinct()
            .ToArray();

        var runEvidence = runIds.Length == 0
            ? new Dictionary<int, int>()
            : await _db.AnalysisRuns
                .AsNoTracking()
                .Where(run => runIds.Contains(run.Id))
                .ToDictionaryAsync(run => run.Id, run => run.EvidenceId, cancellationToken)
                .ConfigureAwait(false);

        var reviewerIds = rows
            .Where(finding => finding.VerifiedByUserId.HasValue)
            .Select(finding => finding.VerifiedByUserId!.Value)
            .Distinct()
            .ToArray();

        var reviewerNames = reviewerIds.Length == 0
            ? new Dictionary<int, string>()
            : await _db.Users
                .AsNoTracking()
                .Where(user => reviewerIds.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
                .ConfigureAwait(false);

        var items = rows
            .Select(finding => ToResponse(
                finding,
                caseId,
                finding.AnalysisRunId.HasValue && runEvidence.TryGetValue(finding.AnalysisRunId.Value, out var evidenceId)
                    ? evidenceId
                    : (int?)null,
                finding.VerifiedByUserId.HasValue && reviewerNames.TryGetValue(finding.VerifiedByUserId.Value, out var name)
                    ? name
                    : null))
            .ToList();

        return ServiceResult<PagedResult<CaseFindingResponse>>.Ok(
            new PagedResult<CaseFindingResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<CaseFindingResponse>> ReviewAsync(
        int userId,
        int findingId,
        ReviewFindingRequest request,
        CancellationToken cancellationToken)
    {
        if (request.VerificationStatus is < 0 or > 2)
        {
            return ServiceResult<CaseFindingResponse>.Fail(
                400, "Invalid review status", "VerificationStatus must be 0 (pending), 1 (confirmed) or 2 (false positive).");
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 2000 })
        {
            return ServiceResult<CaseFindingResponse>.Fail(
                400, "Note too long", "The review note must be 2000 characters or fewer.");
        }

        var finding = await _db.ForensicFindings
            .FirstOrDefaultAsync(candidate => candidate.Id == findingId, cancellationToken)
            .ConfigureAwait(false);

        if (finding is null)
        {
            return ServiceResult<CaseFindingResponse>.Fail(NotFound());
        }

        var caseId = await _db.Investigations
            .AsNoTracking()
            .Where(investigation => investigation.Id == finding.InvestigationId)
            .Select(investigation => (int?)investigation.CaseId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (caseId is null)
        {
            return ServiceResult<CaseFindingResponse>.Fail(NotFound());
        }

        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<CaseFindingResponse>.Fail(NotFound());
        }

        var target = (VerificationStatus)request.VerificationStatus;
        var now = _clock.UtcNow.UtcDateTime;
        var previous = finding.VerificationStatus;

        finding.VerificationStatus = target;
        finding.VerificationNote = note;
        finding.UpdatedAtUtc = now;

        if (target == VerificationStatus.Pending)
        {
            finding.VerifiedByUserId = null;
            finding.VerifiedAtUtc = null;
        }
        else
        {
            finding.VerifiedByUserId = userId;
            finding.VerifiedAtUtc = now;
        }

        _audit.Record(
            target == VerificationStatus.Pending
                ? AuditAction.FindingReopened
                : AuditAction.FindingVerified,
            caseAccess.Case.WorkspaceId,
            userId,
            "ForensicFinding",
            finding.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new
            {
                caseId = caseAccess.Case.Id,
                previousStatus = (int)previous,
                verificationStatus = (int)target,
                hasNote = note is not null,
            });

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<CaseFindingResponse>.Fail(
                409, "Review conflict", "The finding was changed by another reviewer. Reload and try again.");
        }

        var evidenceId = finding.AnalysisRunId.HasValue
            ? await _db.AnalysisRuns
                .AsNoTracking()
                .Where(run => run.Id == finding.AnalysisRunId.Value)
                .Select(run => (int?)run.EvidenceId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false)
            : null;

        var reviewerName = target == VerificationStatus.Pending
            ? null
            : await _db.Users
                .AsNoTracking()
                .Where(user => user.Id == userId)
                .Select(user => user.Name)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

        return ServiceResult<CaseFindingResponse>.Ok(
            ToResponse(finding, caseAccess.Case.Id, evidenceId, reviewerName));
    }

    private static CaseFindingResponse ToResponse(
        ForensicFinding finding,
        int caseId,
        int? evidenceId,
        string? verifiedByName) =>
        new(
            finding.Id,
            caseId,
            finding.InvestigationId,
            finding.AnalysisRunId,
            evidenceId,
            finding.Title,
            finding.Description,
            finding.Category,
            (int)finding.Severity,
            finding.RiskScore,
            finding.AiConfidence,
            finding.AiScore,
            (int)finding.VerificationStatus,
            finding.AttackTechniqueId,
            finding.AttackTactic,
            JsonFields.ReadStringArray(finding.ProvenanceJson, "artifactReferences"),
            verifiedByName,
            finding.VerifiedAtUtc,
            finding.VerificationNote,
            finding.CreatedAtUtc,
            finding.UpdatedAtUtc);

    private static ServiceError NotFound() =>
        new(404, "Not found", "The requested finding or case does not exist or is not accessible.");
}
