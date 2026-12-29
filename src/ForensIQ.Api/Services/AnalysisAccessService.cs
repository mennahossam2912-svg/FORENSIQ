using ForensIQ.Core.Entities;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

public sealed record AnalysisAccess(AnalysisRun Run, EvidenceAccess EvidenceAccess);

/// <summary>
/// Object-level access for analysis runs. Missing or inaccessible runs return null so callers can
/// answer 404 without leaking whether another tenant owns the run.
/// </summary>
public sealed class AnalysisAccessService
{
    private readonly AppDbContext _db;
    private readonly EvidenceAccessService _evidenceAccess;

    public AnalysisAccessService(AppDbContext db, EvidenceAccessService evidenceAccess)
    {
        _db = db;
        _evidenceAccess = evidenceAccess;
    }

    public async Task<AnalysisAccess?> FindReadableAsync(
        int userId,
        int runId,
        CancellationToken cancellationToken)
    {
        var run = await _db.AnalysisRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == runId, cancellationToken)
            .ConfigureAwait(false);

        return run is null ? null : await ResolveAsync(userId, run, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AnalysisAccess?> FindWritableAsync(
        int userId,
        int runId,
        CancellationToken cancellationToken)
    {
        var run = await _db.AnalysisRuns
            .FirstOrDefaultAsync(candidate => candidate.Id == runId, cancellationToken)
            .ConfigureAwait(false);

        return run is null ? null : await ResolveAsync(userId, run, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AnalysisAccess?> ResolveAsync(
        int userId,
        AnalysisRun run,
        CancellationToken cancellationToken)
    {
        var evidence = await _evidenceAccess
            .FindReadableAsync(userId, run.EvidenceId, cancellationToken)
            .ConfigureAwait(false);

        return evidence is null ? null : new AnalysisAccess(run, evidence);
    }
}
