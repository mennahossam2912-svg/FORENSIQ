using ForensIQ.Api.Contracts.Timelines;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>
/// Read-side access to the generated incident timeline of a case. The timeline is produced by the
/// analysis pipeline; this service only projects it for callers who can already read the case.
/// </summary>
public sealed class TimelineService
{
    private readonly AppDbContext _db;
    private readonly CaseAccessService _caseAccess;

    public TimelineService(AppDbContext db, CaseAccessService caseAccess)
    {
        _db = db;
        _caseAccess = caseAccess;
    }

    public async Task<ServiceResult<CaseTimelineResponse>> GetForCaseAsync(
        int userId,
        int caseId,
        CancellationToken cancellationToken)
    {
        var access = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<CaseTimelineResponse>.Fail(CaseErrors.NotFound());
        }

        var timeline = await _db.Timelines
            .AsNoTracking()
            .Where(candidate => _db.Investigations.Any(
                investigation => investigation.Id == candidate.InvestigationId &&
                                 investigation.CaseId == caseId))
            .OrderByDescending(candidate => candidate.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (timeline is null)
        {
            // No pipeline-generated timeline exists for this case. Derive an honest
            // investigation-activity timeline from real records (evidence, runs,
            // findings) instead of returning nothing or fabricating forensic events.
            var derived = await BuildDerivedEventsAsync(caseId, cancellationToken)
                .ConfigureAwait(false);

            return ServiceResult<CaseTimelineResponse>.Ok(
                new CaseTimelineResponse(null, null, null, derived));
        }

        var events = await _db.TimelineEvents
            .AsNoTracking()
            .Where(timelineEvent => timelineEvent.TimelineId == timeline.Id)
            .OrderBy(timelineEvent => timelineEvent.SortOrder)
            .ThenBy(timelineEvent => timelineEvent.OccurredAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = events
            .Select(timelineEvent => new TimelineEventItemResponse(
                timelineEvent.Id,
                (int)timelineEvent.TimelineEventType,
                timelineEvent.OccurredAtUtc,
                timelineEvent.Title,
                timelineEvent.Description,
                timelineEvent.IsSuspicious,
                timelineEvent.AttackTechniqueId,
                timelineEvent.EvidenceReference,
                timelineEvent.ForensicFindingId))
            .ToList();

        return ServiceResult<CaseTimelineResponse>.Ok(new CaseTimelineResponse(
            timeline.Id,
            timeline.Version,
            timeline.GeneratedAtUtc,
            items));
    }

    /// <summary>
    /// Builds timeline items from real case records when no stored <see cref="Timeline"/> exists.
    /// Every timestamp and reference comes from the database; nothing is invented.
    /// </summary>
    private async Task<List<TimelineEventItemResponse>> BuildDerivedEventsAsync(
        int caseId,
        CancellationToken cancellationToken)
    {
        var events = new List<TimelineEventItemResponse>();

        var evidenceItems = await _db.Evidence
            .AsNoTracking()
            .Where(evidence => evidence.CaseId == caseId && !evidence.IsDeleted)
            .OrderBy(evidence => evidence.UploadedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var evidence in evidenceItems)
        {
            events.Add(new TimelineEventItemResponse(
                -evidence.Id,
                (int)TimelineEventType.FileActivity,
                evidence.UploadedAtUtc,
                $"Evidence uploaded: {evidence.FileName}",
                $"{evidence.EvidenceType} capture, {evidence.SizeBytes:N0} bytes, SHA-256 {ShortHash(evidence.IntegrityHash)}.",
                false,
                null,
                $"evidence/{evidence.Id}",
                null));

            if (evidence.VerifiedAtUtc is { } verifiedAt)
            {
                events.Add(new TimelineEventItemResponse(
                    -(evidence.Id * 1000 + 1),
                    (int)TimelineEventType.FileActivity,
                    verifiedAt,
                    $"Evidence verified: {evidence.FileName}",
                    "Integrity hash confirmed against the stored bytes.",
                    false,
                    null,
                    $"evidence/{evidence.Id}",
                    null));
            }
        }

        var runs = await _db.AnalysisRuns
            .AsNoTracking()
            .Where(run => _db.Evidence.Any(
                evidence => evidence.Id == run.EvidenceId && evidence.CaseId == caseId))
            .OrderBy(run => run.CreatedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var fileNames = evidenceItems.ToDictionary(evidence => evidence.Id, evidence => evidence.FileName);

        foreach (var run in runs)
        {
            fileNames.TryGetValue(run.EvidenceId, out var fileName);
            var label = $"Analysis run #{run.Id} on {(fileName ?? $"evidence {run.EvidenceId}")}";

            events.Add(new TimelineEventItemResponse(
                -run.Id,
                (int)TimelineEventType.Other,
                run.CreatedAtUtc,
                $"{label} queued",
                $"Attempt {run.AttemptNumber}; tool {run.VolatilityToolName} {run.VolatilityToolVersion}.",
                false,
                null,
                $"run/{run.Id}",
                null));

            if (run.CompletedAtUtc is { } completedAt)
            {
                var terminal = run.AnalysisRunStatus switch
                {
                    AnalysisRunStatus.Completed or AnalysisRunStatus.CompletedWithWarnings
                        => $"completed (score {run.DeterministicScore?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "n/a"})",
                    AnalysisRunStatus.Failed => $"failed: {run.FailureReason ?? "unknown error"}",
                    AnalysisRunStatus.Cancelled => "cancelled",
                    _ => "finished",
                };

                events.Add(new TimelineEventItemResponse(
                    -(run.Id * 1000 + 2),
                    (int)TimelineEventType.Other,
                    completedAt,
                    $"{label} {terminal}",
                    run.AnalysisRunStatus is AnalysisRunStatus.Failed or AnalysisRunStatus.Cancelled
                        ? "The run reached a terminal state without usable output."
                        : "Normalized artifacts and advisory findings were produced for review.",
                    run.AnalysisRunStatus == AnalysisRunStatus.Failed,
                    null,
                    $"run/{run.Id}",
                    null));
            }
        }

        var findings = await _db.ForensicFindings
            .AsNoTracking()
            .Where(finding => _db.Investigations.Any(
                investigation => investigation.Id == finding.InvestigationId &&
                                 investigation.CaseId == caseId))
            .OrderBy(finding => finding.CreatedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var finding in findings)
        {
            var artifactRef = JsonFields
                .ReadStringArray(finding.ProvenanceJson, "artifactReferences")
                .FirstOrDefault();

            events.Add(new TimelineEventItemResponse(
                finding.Id,
                (int)MapFindingType(finding.Category),
                finding.CreatedAtUtc,
                $"Finding: {finding.Title}",
                finding.VerificationStatus == VerificationStatus.Confirmed
                    ? $"Confirmed by reviewer. {finding.Description}"
                    : finding.VerificationStatus == VerificationStatus.FalsePositive
                        ? $"Marked false positive. {finding.Description}"
                        : $"Advisory, awaiting review. {finding.Description}",
                finding.Severity >= FindingSeverity.Medium,
                finding.AttackTechniqueId,
                artifactRef ?? $"finding/{finding.Id}",
                finding.Id));
        }

        return events
            .OrderBy(timelineEvent => timelineEvent.OccurredAtUtc)
            .ToList();
    }

    private static TimelineEventType MapFindingType(string category) =>
        category switch
        {
            "Execution" => TimelineEventType.ProcessStart,
            "Command and Control" => TimelineEventType.NetworkConnection,
            "Persistence" => TimelineEventType.RegistryActivity,
            "Defense Evasion" => TimelineEventType.CodeInjection,
            _ => TimelineEventType.Other,
        };

    private static string ShortHash(string hash) =>
        string.IsNullOrEmpty(hash) ? "unavailable" : hash[..Math.Min(12, hash.Length)];
}
