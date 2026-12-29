using System.Globalization;
using ForensIQ.Api.Logging;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

public sealed record RawDumpSweepResult(
    int ExpiredSessions,
    int RawDumpsProcessed,
    bool Skipped,
    string JobStatus);

/// <summary>
/// Safety net for unfinished uploads and raw dumps whose terminal deletion was missed. The deletion
/// itself is delegated to <see cref="RawDumpDeletionService"/> so the manual <c>finally</c> path and
/// this sweep record identical outcomes.
/// </summary>
public sealed class RawDumpSweeper
{
    private static readonly AnalysisRunStatus[] TerminalRunStatuses =
    [
        AnalysisRunStatus.Completed,
        AnalysisRunStatus.CompletedWithWarnings,
        AnalysisRunStatus.Failed,
        AnalysisRunStatus.Cancelled,
    ];

    private const int MaxSweepAttempts = 5;

    private static readonly UploadSessionStatus[] OpenSessionStatuses =
    [
        UploadSessionStatus.Created,
        UploadSessionStatus.Uploading,
        UploadSessionStatus.Paused,
    ];

    private readonly AppDbContext _db;
    private readonly IEvidenceStorage _storage;
    private readonly RawDumpDeletionService _deletion;
    private readonly IClock _clock;
    private readonly ILogger<RawDumpSweeper> _logger;

    public RawDumpSweeper(
        AppDbContext db,
        IEvidenceStorage storage,
        RawDumpDeletionService deletion,
        IClock clock,
        ILogger<RawDumpSweeper> logger)
    {
        _db = db;
        _storage = storage;
        _deletion = deletion;
        _clock = clock;
        _logger = logger;
    }

    public async Task<RawDumpSweepResult> SweepAsync(
        CancellationToken cancellationToken,
        bool force = false)
    {
        var now = _clock.UtcNow.UtcDateTime;
        var deduplicationKey = force
            ? $"raw-dump-sweep:manual:{Guid.NewGuid():N}"
            : $"raw-dump-sweep:{now:yyyyMMddHH}";

        var job = await _db.JobRecords
            .FirstOrDefaultAsync(candidate => candidate.DeduplicationKey == deduplicationKey, cancellationToken)
            .ConfigureAwait(false);

        if (job is not null && ShouldSkip(job, now))
        {
            return new RawDumpSweepResult(0, 0, true, job.JobStatus.ToString());
        }

        if (job is { JobStatus: JobStatus.Failed, AttemptCount: >= MaxSweepAttempts })
        {
            job.JobStatus = JobStatus.DeadLettered;
            job.LeaseOwner = null;
            job.LeaseExpiresAtUtc = null;
            job.UpdatedAtUtc = now;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new RawDumpSweepResult(0, 0, true, job.JobStatus.ToString());
        }

        if (job is null)
        {
            job = new JobRecord
            {
                JobType = JobType.RawDumpSweep,
                JobStatus = JobStatus.Leased,
                Priority = 0,
                DeduplicationKey = deduplicationKey,
                PayloadJson = "{}",
                AttemptCount = 1,
                MaxAttempts = MaxSweepAttempts,
                LeaseOwner = LeaseOwner(),
                LeaseExpiresAtUtc = now.AddMinutes(10),
                ScheduledAtUtc = now,
                StartedAtUtc = now,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            _db.JobRecords.Add(job);
        }
        else
        {
            job.JobStatus = JobStatus.Leased;
            job.AttemptCount++;
            job.LeaseOwner = LeaseOwner();
            job.LeaseExpiresAtUtc = now.AddMinutes(10);
            job.StartedAtUtc = now;
            job.CompletedAtUtc = null;
            job.LastError = null;
            job.UpdatedAtUtc = now;
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // Another instance claimed this hour's sweep first.
            _db.Entry(job).State = EntityState.Detached;
            return new RawDumpSweepResult(0, 0, true, JobStatus.Leased.ToString());
        }

        var expiredSessions = 0;
        var rawDumpsProcessed = 0;

        try
        {
            expiredSessions = await ExpireUploadsAsync(now, cancellationToken).ConfigureAwait(false);

            var candidates = await (
                    from run in _db.AnalysisRuns.AsNoTracking()
                    join evidence in _db.Evidence.AsNoTracking() on run.EvidenceId equals evidence.Id
                    where TerminalRunStatuses.Contains(run.AnalysisRunStatus) &&
                          evidence.RawDumpDeletionOutcome == DeletionOutcome.NotRequested
                    select new { run.Id, run.EvidenceId })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var candidate in candidates
                         .GroupBy(candidate => candidate.EvidenceId)
                         .Select(group => group.OrderByDescending(item => item.Id).First()))
            {
                var attempt = await _deletion
                    .DeleteAsync(
                        candidate.EvidenceId,
                        candidate.Id,
                        "RawDumpSweep",
                        null,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (attempt.Changed)
                {
                    rawDumpsProcessed++;
                }
            }

            job.JobStatus = JobStatus.Completed;
            job.CompletedAtUtc = _clock.UtcNow.UtcDateTime;
            job.LeaseOwner = null;
            job.LeaseExpiresAtUtc = null;
            job.UpdatedAtUtc = _clock.UtcNow.UtcDateTime;

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return new RawDumpSweepResult(expiredSessions, rawDumpsProcessed, false, job.JobStatus.ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DbUpdateException)
        {
            EvidenceLog.SweepFailed(_logger);

            job.JobStatus = job.AttemptCount >= job.MaxAttempts ? JobStatus.DeadLettered : JobStatus.Failed;
            job.LastError = "The sweep could not complete. See server logs.";
            job.LeaseOwner = null;
            job.LeaseExpiresAtUtc = null;
            job.UpdatedAtUtc = _clock.UtcNow.UtcDateTime;

            try
            {
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception saveException) when (saveException is DbUpdateException or IOException)
            {
                EvidenceLog.SweepPersistFailed(_logger);
            }

            return new RawDumpSweepResult(expiredSessions, rawDumpsProcessed, false, job.JobStatus.ToString());
        }
    }

    private async Task<int> ExpireUploadsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var expired = await _db.UploadSessions
            .Where(session =>
                OpenSessionStatuses.Contains(session.UploadSessionStatus) &&
                session.ExpiresAtUtc <= now)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var session in expired)
        {
            session.UploadSessionStatus = UploadSessionStatus.Expired;
            session.FailureReason = "The upload session expired before completion.";
            session.LastActivityAtUtc = now;

            var evidence = await _db.Evidence
                .FirstOrDefaultAsync(candidate => candidate.Id == session.EvidenceId, cancellationToken)
                .ConfigureAwait(false);

            if (evidence is null)
            {
                continue;
            }

            if (evidence.EvidenceStatus is EvidenceStatus.Created or EvidenceStatus.Uploading)
            {
                evidence.EvidenceStatus = EvidenceStatus.Failed;
                evidence.UpdatedAtUtc = now;
            }

            if (_storage.Exists(evidence.StoragePath))
            {
                try
                {
                    await _storage.DeleteAsync(evidence.StoragePath, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    EvidenceLog.ExpiredCleanupFailed(_logger, session.Id);
                }
            }
        }

        if (expired.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return expired.Count;
    }

    private static bool ShouldSkip(JobRecord job, DateTime now)
    {
        if (job.JobStatus is JobStatus.Completed or JobStatus.DeadLettered or JobStatus.Leased or JobStatus.Running)
        {
            return job.LeaseExpiresAtUtc is null || job.LeaseExpiresAtUtc > now;
        }

        return false;
    }

    private static string LeaseOwner()
    {
        var owner = Environment.MachineName;
        return owner.Length <= 200 ? owner : owner[..200];
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
