using System.Globalization;
using System.Text.Json;
using ForensIQ.Api.Logging;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

public sealed record RawDumpDeletionAttempt(
    DeletionOutcome Outcome,
    string Method,
    string? Verification,
    DateTime AttemptedAtUtc,
    DateTime? DeletedAtUtc,
    bool Changed);

/// <summary>
/// Deletes a raw memory dump and records the real outcome on the evidence row, the optional analysis
/// run, the append-only custody log and the audit log. It never claims secure overwrite. The same
/// service is used by the terminal-state <c>finally</c> path in later phases and by the sweep worker.
/// </summary>
public sealed class RawDumpDeletionService
{
    private const string FileSystemMethod = "FileSystem.Delete";
    private const string MissingFileMethod = "FileSystem.Missing";

    private static readonly SemaphoreSlim DeletionGate = new(1, 1);

    private readonly AppDbContext _db;
    private readonly IEvidenceStorage _storage;
    private readonly CustodyService _custody;
    private readonly AuditService _audit;
    private readonly IClock _clock;
    private readonly ILogger<RawDumpDeletionService> _logger;

    public RawDumpDeletionService(
        AppDbContext db,
        IEvidenceStorage storage,
        CustodyService custody,
        AuditService audit,
        IClock clock,
        ILogger<RawDumpDeletionService> logger)
    {
        _db = db;
        _storage = storage;
        _custody = custody;
        _audit = audit;
        _clock = clock;
        _logger = logger;
    }

    public async Task<RawDumpDeletionAttempt> DeleteAsync(
        int evidenceId,
        int? analysisRunId,
        string trigger,
        int? performedByUserId,
        CancellationToken cancellationToken)
    {
        await DeletionGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var evidence = await _db.Evidence
                .FirstOrDefaultAsync(candidate => candidate.Id == evidenceId, cancellationToken)
                .ConfigureAwait(false);

            if (evidence is null)
            {
                return new RawDumpDeletionAttempt(
                    DeletionOutcome.NotSupported,
                    MissingFileMethod,
                    "Evidence metadata was not found.",
                    _clock.UtcNow.UtcDateTime,
                    null,
                    false);
            }

            var run = analysisRunId is { } runId
                ? await _db.AnalysisRuns
                    .FirstOrDefaultAsync(candidate => candidate.Id == runId, cancellationToken)
                    .ConfigureAwait(false)
                : null;

            var now = _clock.UtcNow.UtcDateTime;
            var alreadyDeleted = evidence.RawDumpDeletionOutcome == DeletionOutcome.Succeeded &&
                                 !_storage.Exists(evidence.StoragePath);

            if (alreadyDeleted)
            {
                return new RawDumpDeletionAttempt(
                    DeletionOutcome.Succeeded,
                    evidence.RawDumpDeletionMethod ?? FileSystemMethod,
                    evidence.RawDumpDeletionVerification,
                    now,
                    evidence.RawDumpDeletedAtUtc,
                    false);
            }

            string method;
            string verification;
            DeletionOutcome outcome;
            DateTime? deletedAtUtc;

            if (!_storage.Exists(evidence.StoragePath))
            {
                method = MissingFileMethod;
                verification = "No file was present at the recorded storage path; no bytes were deleted.";
                outcome = DeletionOutcome.Succeeded;
                deletedAtUtc = now;
            }
            else
            {
                try
                {
                    await _storage.DeleteAsync(evidence.StoragePath, cancellationToken).ConfigureAwait(false);
                    var stillExists = _storage.Exists(evidence.StoragePath);
                    method = FileSystemMethod;
                    outcome = stillExists ? DeletionOutcome.Failed : DeletionOutcome.Succeeded;
                    verification = stillExists
                        ? "The storage provider returned without error but the path still exists."
                        : "The file is no longer present at the recorded storage path.";
                    deletedAtUtc = stillExists ? null : now;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    EvidenceLog.DeletionFailed(_logger, evidence.Id, trigger);
                    method = FileSystemMethod;
                    outcome = DeletionOutcome.Failed;
                    verification = "The storage provider could not delete the file. The file may still exist.";
                    deletedAtUtc = null;
                }
            }

            evidence.RawDumpDeletionOutcome = outcome;
            evidence.RawDumpDeletionMethod = method;
            evidence.RawDumpDeletionVerification = Truncate(verification, 500);
            if (deletedAtUtc is { } deletedAt)
            {
                evidence.RawDumpDeletedAtUtc = deletedAt;
            }

            evidence.UpdatedAtUtc = now;

            if (run is not null)
            {
                run.RawDumpDeletionAttemptedAtUtc = now;
                run.RawDumpDeletionOutcome = outcome;
                run.RawDumpDeletionMethod = method;
                run.RawDumpDeletionVerification = Truncate(verification, 500);
                run.UpdatedAtUtc = now;
            }

            _custody.Record(
                evidence.Id,
                CustodyAction.RawDumpDeleted,
                performedByUserId,
                NormalizeHash(evidence.IntegrityHash),
                JsonDetails(trigger, method, outcome, verification));

            _audit.Record(
                AuditAction.EvidenceDeleted,
                await WorkspaceIdForEvidenceAsync(evidence.Id, cancellationToken).ConfigureAwait(false),
                performedByUserId,
                "Evidence",
                evidence.Id.ToString(CultureInfo.InvariantCulture),
                new { rawDumpDeletion = true, trigger, outcome = outcome.ToString(), method });

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return new RawDumpDeletionAttempt(outcome, method, verification, now, deletedAtUtc, true);
        }
        finally
        {
            DeletionGate.Release();
        }
    }

    private async Task<int?> WorkspaceIdForEvidenceAsync(
        int evidenceId,
        CancellationToken cancellationToken)
    {
        return await (
                from evidence in _db.Evidence.AsNoTracking()
                join @case in _db.Cases.AsNoTracking() on evidence.CaseId equals @case.Id
                where evidence.Id == evidenceId
                select (int?)@case.WorkspaceId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static string? NormalizeHash(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Length != 64 ? null : value.ToLowerInvariant();

    private static string JsonDetails(string trigger, string method, DeletionOutcome outcome, string verification) =>
        JsonSerializer.Serialize(new
        {
            trigger = trigger.Length <= 100 ? trigger : trigger[..100],
            method,
            outcome = outcome.ToString(),
            verification = verification.Length <= 400 ? verification : verification[..400],
        });

    private static string? Truncate(string? value, int maxLength) =>
        value is null ? null : value.Length <= maxLength ? value : value[..maxLength];
}
