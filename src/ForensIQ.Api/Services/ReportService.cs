using System.Text.Json;
using ForensIQ.Core.Abstractions;
using ForensIQ.Api.Contracts.Reports;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>
/// Generates immutable, versioned reports from real case data. Each generation assembles a
/// snapshot (case, evidence, runs, findings with review state, timeline, notes), stores the
/// snapshot JSON in protected storage and links every finding via ReportFinding rows.
/// </summary>
public sealed class ReportService
{
    public const string SnapshotSchemaVersion = "forensiq.report.v1";

    private const int MaxTimelineEvents = 1000;
    private const int MaxNotes = 50;
    private const int MaxSuspiciousArtifacts = 200;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly CaseAccessService _caseAccess;
    private readonly IEvidenceStorage _storage;
    private readonly AuditService _audit;
    private readonly IClock _clock;

    public ReportService(
        AppDbContext db,
        CaseAccessService caseAccess,
        IEvidenceStorage storage,
        AuditService audit,
        IClock clock)
    {
        _db = db;
        _caseAccess = caseAccess;
        _storage = storage;
        _audit = audit;
        _clock = clock;
    }

    public async Task<ServiceResult<PagedResult<ReportListItem>>> ListForCaseAsync(
        int userId,
        int caseId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<PagedResult<ReportListItem>>.Fail(NotFound());
        }

        var investigationIds = _db.Investigations
            .AsNoTracking()
            .Where(investigation => investigation.CaseId == caseId)
            .Select(investigation => investigation.Id);

        var query = _db.Reports
            .AsNoTracking()
            .Where(report => investigationIds.Contains(report.InvestigationId));

        var normalized = new PageRequest { Page = page, PageSize = pageSize }.Normalized();
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await query
            .OrderByDescending(report => report.GeneratedAtUtc)
            .Skip(normalized.Skip)
            .Take(normalized.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var generatorIds = rows.Select(report => report.GeneratedByUserId).Distinct().ToArray();
        var generatorNames = await _db.Users
            .AsNoTracking()
            .Where(user => generatorIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
            .ConfigureAwait(false);

        var items = rows
            .Select(report => new ReportListItem(
                report.Id,
                report.InvestigationId,
                report.Title,
                (int)report.ReportType,
                (int)report.ReportStatus,
                report.LatestVersionNumber,
                report.GeneratedAtUtc,
                generatorNames.GetValueOrDefault(report.GeneratedByUserId, "Unknown")))
            .ToList();

        return ServiceResult<PagedResult<ReportListItem>>.Ok(
            new PagedResult<ReportListItem>(items, normalized.Page, normalized.PageSize, total));
    }

    public async Task<ServiceResult<ReportDetailResponse>> GenerateAsync(
        int userId,
        int caseId,
        GenerateReportRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ReportType is < 0 or > 1)
        {
            return ServiceResult<ReportDetailResponse>.Fail(
                400, "Invalid report type", "ReportType must be 0 (technical) or 1 (executive).");
        }

        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<ReportDetailResponse>.Fail(NotFound());
        }

        var @case = caseAccess.Case;
        var now = _clock.UtcNow.UtcDateTime;

        var investigation = await _db.Investigations
            .FirstOrDefaultAsync(candidate => candidate.CaseId == caseId, cancellationToken)
            .ConfigureAwait(false);

        if (investigation is null)
        {
            investigation = new Investigation
            {
                CaseId = caseId,
                Title = Truncate(@case.Title, 200),
                InvestigationStatus = InvestigationStatus.Active,
                CreatedByUserId = userId,
                StartedAtUtc = now,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            _db.Investigations.Add(investigation);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var snapshot = await BuildSnapshotAsync(
            @case, investigation, userId, now, cancellationToken).ConfigureAwait(false);

        var snapshotJson = JsonSerializer.Serialize(snapshot, JsonOptions);
        var reportType = (ReportType)request.ReportType;
        var title = string.IsNullOrWhiteSpace(request.Title)
            ? $"{(@case.CaseNumber)} — {(reportType == ReportType.Executive ? "Executive summary" : "Technical report")}"
            : Truncate(request.Title.Trim(), 300);

        var existing = await _db.Reports
            .Where(candidate =>
                candidate.InvestigationId == investigation.Id &&
                candidate.ReportType == reportType)
            .OrderByDescending(candidate => candidate.LatestVersionNumber)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var versionNumber = existing is null ? 1 : existing.LatestVersionNumber + 1;

        // Write the snapshot before touching report rows so a storage failure cannot
        // leave a version-less report behind.
        var relativePath = $"reports/{investigation.Id}/{(int)reportType}-v{versionNumber}.snapshot.json";
        var (sha256, sizeBytes) = await AnalysisOutputStore
            .WriteJsonAsync(_storage, relativePath, snapshotJson, cancellationToken)
            .ConfigureAwait(false);

        Report report;
        if (existing is null)
        {
            report = new Report
            {
                InvestigationId = investigation.Id,
                ReportType = reportType,
                Title = title,
                ReportStatus = ReportStatus.Generated,
                GeneratedByUserId = userId,
                GeneratedAtUtc = now,
                LatestVersionNumber = versionNumber,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            _db.Reports.Add(report);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            report = existing;
            report.Title = title;
            report.ReportStatus = ReportStatus.Generated;
            report.GeneratedByUserId = userId;
            report.GeneratedAtUtc = now;
            report.UpdatedAtUtc = now;
        }

        var version = new ReportVersion
        {
            ReportId = report.Id,
            VersionNumber = versionNumber,
            ReportStatus = ReportStatus.Generated,
            StoragePath = relativePath,
            Sha256 = sha256,
            SizeBytes = sizeBytes,
            SnapshotJson = snapshotJson,
            SchemaVersion = SnapshotSchemaVersion,
            GeneratedByUserId = userId,
            GeneratedAtUtc = now,
        };
        _db.ReportVersions.Add(version);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        foreach (var finding in snapshot.Findings)
        {
            _db.ReportFindings.Add(new ReportFinding
            {
                ReportVersionId = version.Id,
                ForensicFindingId = finding.Id,
                IsIncluded = true,
                CreatedAtUtc = now,
            });
        }

        report.LatestVersionNumber = versionNumber;

        _audit.Record(
            AuditAction.ReportGenerated,
            @case.WorkspaceId,
            userId,
            "Report",
            report.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new { caseId, reportType = (int)reportType, versionNumber });

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<ReportDetailResponse>.Fail(
                409, "Report conflict", "The report was modified concurrently. Try generating again.");
        }

        return await GetAsync(userId, report.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ServiceResult<ReportDetailResponse>> GetAsync(
        int userId,
        int reportId,
        CancellationToken cancellationToken)
    {
        var report = await _db.Reports
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == reportId, cancellationToken)
            .ConfigureAwait(false);

        if (report is null)
        {
            return ServiceResult<ReportDetailResponse>.Fail(NotFound());
        }

        var caseId = await _db.Investigations
            .AsNoTracking()
            .Where(investigation => investigation.Id == report.InvestigationId)
            .Select(investigation => (int?)investigation.CaseId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (caseId is null)
        {
            return ServiceResult<ReportDetailResponse>.Fail(NotFound());
        }

        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<ReportDetailResponse>.Fail(NotFound());
        }

        var versions = await _db.ReportVersions
            .AsNoTracking()
            .Where(version => version.ReportId == reportId)
            .OrderByDescending(version => version.VersionNumber)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var generatorIds = versions.Select(version => version.GeneratedByUserId)
            .Append(report.GeneratedByUserId)
            .Distinct()
            .ToArray();

        var generatorNames = await _db.Users
            .AsNoTracking()
            .Where(user => generatorIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
            .ConfigureAwait(false);

        var latest = versions.FirstOrDefault(version => version.VersionNumber == report.LatestVersionNumber)
                     ?? versions.FirstOrDefault();

        if (latest is null)
        {
            return ServiceResult<ReportDetailResponse>.Fail(
                500, "Report has no versions", "The stored report is missing its snapshot version.");
        }

        ReportSnapshot snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<ReportSnapshot>(latest.SnapshotJson, JsonOptions)
                       ?? throw new JsonException("Empty snapshot.");
        }
        catch (JsonException)
        {
            return ServiceResult<ReportDetailResponse>.Fail(
                500, "Unreadable snapshot", "The stored report snapshot could not be parsed.");
        }

        return ServiceResult<ReportDetailResponse>.Ok(new ReportDetailResponse(
            report.Id,
            report.InvestigationId,
            report.Title,
            (int)report.ReportType,
            (int)report.ReportStatus,
            report.LatestVersionNumber,
            report.GeneratedAtUtc,
            generatorNames.GetValueOrDefault(report.GeneratedByUserId, "Unknown"),
            versions
                .Select(version => new ReportVersionItem(
                    version.Id,
                    version.VersionNumber,
                    (int)version.ReportStatus,
                    version.Sha256,
                    version.SizeBytes,
                    version.GeneratedAtUtc,
                    generatorNames.GetValueOrDefault(version.GeneratedByUserId, "Unknown")))
                .ToList(),
            snapshot));
    }

    private async Task<ReportSnapshot> BuildSnapshotAsync(
        Case @case,
        Investigation investigation,
        int userId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var evidenceRows = await (
                from item in _db.Evidence.AsNoTracking()
                join uploader in _db.Users.AsNoTracking() on item.UploadedByUserId equals uploader.Id
                where item.CaseId == @case.Id && !item.IsDeleted
                orderby item.UploadedAtUtc
                select new
                {
                    item.Id,
                    item.FileName,
                    item.EvidenceType,
                    item.EvidenceStatus,
                    item.SizeBytes,
                    item.IntegrityHash,
                    uploader.Name,
                    item.UploadedAtUtc,
                })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var runRows = await (
                from run in _db.AnalysisRuns.AsNoTracking()
                join item in _db.Evidence.AsNoTracking() on run.EvidenceId equals item.Id
                where item.CaseId == @case.Id && !item.IsDeleted
                orderby run.Id descending
                select new
                {
                    run.Id,
                    run.EvidenceId,
                    item.FileName,
                    run.AnalysisRunStatus,
                    run.AttemptNumber,
                    run.DeterministicScore,
                    run.AiBlendedScore,
                    run.VolatilityToolName,
                    run.CreatedAtUtc,
                    run.CompletedAtUtc,
                })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var investigationIds = _db.Investigations
            .AsNoTracking()
            .Where(candidate => candidate.CaseId == @case.Id)
            .Select(candidate => candidate.Id);

        var findingRows = await _db.ForensicFindings
            .AsNoTracking()
            .Where(finding => investigationIds.Contains(finding.InvestigationId))
            .OrderByDescending(finding => finding.RiskScore)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var reviewerIds = findingRows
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

        var findings = findingRows
            .Select(finding => new ReportFindingItem(
                finding.Id,
                finding.AnalysisRunId,
                finding.Title,
                finding.Description,
                finding.Category,
                (int)finding.Severity,
                finding.RiskScore,
                (int)finding.VerificationStatus,
                finding.AttackTechniqueId,
                finding.AttackTactic,
                finding.VerifiedByUserId.HasValue
                    ? reviewerNames.GetValueOrDefault(finding.VerifiedByUserId.Value)
                    : null,
                finding.VerifiedAtUtc,
                finding.VerificationNote,
                JsonFields.ReadStringArray(finding.ProvenanceJson, "artifactReferences")))
            .ToList();

        var timelineRows = await (
                from timeline in _db.Timelines.AsNoTracking()
                join timelineInvestigation in _db.Investigations.AsNoTracking()
                    on timeline.InvestigationId equals timelineInvestigation.Id
                join timelineEvent in _db.TimelineEvents.AsNoTracking()
                    on timeline.Id equals timelineEvent.TimelineId
                where timelineInvestigation.CaseId == @case.Id
                orderby timelineEvent.OccurredAtUtc
                select new
                {
                    timelineEvent.Id,
                    timelineEvent.OccurredAtUtc,
                    timelineEvent.Title,
                    timelineEvent.Description,
                    timelineEvent.IsSuspicious,
                    timelineEvent.AttackTechniqueId,
                })
            .Take(MaxTimelineEvents)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var latestCompletedRunId = runRows
            .Where(run =>
                (AnalysisRunStatus)run.AnalysisRunStatus is AnalysisRunStatus.Completed or
                    AnalysisRunStatus.CompletedWithWarnings)
            .Select(run => run.Id)
            .Cast<int?>()
            .FirstOrDefault();

        var suspiciousArtifacts = latestCompletedRunId is null
            ? []
            : await _db.NormalizedArtifacts
                .AsNoTracking()
                .Where(artifact =>
                    artifact.AnalysisRunId == latestCompletedRunId.Value && artifact.IsSuspicious)
                .OrderBy(artifact => artifact.Id)
                .Take(MaxSuspiciousArtifacts)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        var artifactItems = suspiciousArtifacts
            .Select(artifact => new ReportArtifactItem(
                artifact.StableId,
                (int)artifact.ArtifactType,
                artifact.Name,
                artifact.IsSuspicious,
                JsonFields.ReadStringArray(artifact.DataJson, "indicators"),
                artifact.OccurredAtUtc))
            .ToList();

        var noteRows = await _db.InvestigationNotes
            .AsNoTracking()
            .Where(note => note.InvestigationId == investigation.Id)
            .OrderByDescending(note => note.CreatedAtUtc)
            .Take(MaxNotes)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var authorIds = noteRows.Select(note => note.AuthorUserId).Distinct().ToArray();
        var authorNames = authorIds.Length == 0
            ? new Dictionary<int, string>()
            : await _db.Users
                .AsNoTracking()
                .Where(user => authorIds.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
                .ConfigureAwait(false);

        var generatorName = await _db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.Name)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? "Unknown";

        return new ReportSnapshot(
            SnapshotSchemaVersion,
            @case.CaseNumber,
            @case.Title,
            @case.Description,
            (int)@case.CaseStatus,
            now.ToString("O"),
            generatorName,
            evidenceRows
                .Select(item => new ReportEvidenceItem(
                    item.Id,
                    item.FileName,
                    (int)item.EvidenceType,
                    (int)item.EvidenceStatus,
                    item.SizeBytes,
                    item.IntegrityHash,
                    item.Name,
                    item.UploadedAtUtc))
                .ToList(),
            runRows
                .Select(run => new ReportRunItem(
                    run.Id,
                    run.EvidenceId,
                    run.FileName,
                    (int)run.AnalysisRunStatus,
                    run.AttemptNumber,
                    run.DeterministicScore,
                    run.AiBlendedScore,
                    run.VolatilityToolName,
                    run.CreatedAtUtc,
                    run.CompletedAtUtc))
                .ToList(),
            findings,
            timelineRows
                .Select(item => new ReportEventItem(
                    item.Id,
                    item.OccurredAtUtc,
                    item.Title,
                    item.Description,
                    item.IsSuspicious,
                    item.AttackTechniqueId))
                .ToList(),
            artifactItems,
            noteRows
                .Select(note => new ReportNoteItem(
                    note.Id,
                    authorNames.GetValueOrDefault(note.AuthorUserId, "Unknown"),
                    note.Content,
                    note.CreatedAtUtc))
                .ToList());
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static ServiceError NotFound() =>
        new(404, "Not found", "The requested report or case does not exist or is not accessible.");
}
