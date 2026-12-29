using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using ForensIQ.Api.Contracts.Analysis;
using ForensIQ.Api.Contracts.Evidence;
using ForensIQ.Api.Logging;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ForensIQ.Api.Services;

/// <summary>
/// Application service for analysis runs. Controllers stay thin: access checks, state transitions,
/// durable jobs and safe failure mapping all happen here.
/// </summary>
public sealed class AnalysisService
{
    private const string AnalysisEntityType = "AnalysisRun";

    private static readonly AnalysisRunStatus[] ActiveStatuses =
    [
        AnalysisRunStatus.Queued,
        AnalysisRunStatus.Running,
    ];

    private static readonly AnalysisRunStatus[] TerminalStatuses =
    [
        AnalysisRunStatus.Completed,
        AnalysisRunStatus.CompletedWithWarnings,
        AnalysisRunStatus.Failed,
        AnalysisRunStatus.Cancelled,
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly CaseAccessService _caseAccess;
    private readonly EvidenceAccessService _evidenceAccess;
    private readonly AnalysisAccessService _analysisAccess;
    private readonly AnalysisPipelineService _pipeline;
    private readonly AuditService _audit;
    private readonly CustodyService _custody;
    private readonly IClock _clock;
    private readonly ILogger<AnalysisService> _logger;

    public AnalysisService(
        AppDbContext db,
        CaseAccessService caseAccess,
        EvidenceAccessService evidenceAccess,
        AnalysisAccessService analysisAccess,
        AnalysisPipelineService pipeline,
        AuditService audit,
        CustodyService custody,
        IClock clock,
        ILogger<AnalysisService> logger)
    {
        _db = db;
        _caseAccess = caseAccess;
        _evidenceAccess = evidenceAccess;
        _analysisAccess = analysisAccess;
        _pipeline = pipeline;
        _audit = audit;
        _custody = custody;
        _clock = clock;
        _logger = logger;
    }

    public async Task<ServiceResult<AnalysisStartResponse>> StartAsync(
        int userId,
        int evidenceId,
        StartAnalysisRequest request,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var evidenceAccess = await _evidenceAccess
            .FindWritableAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);
        if (evidenceAccess is null)
        {
            return ServiceResult<AnalysisStartResponse>.Fail(AnalysisErrors.NotFound());
        }

        if (!evidenceAccess.CanWrite)
        {
            return ServiceResult<AnalysisStartResponse>.Fail(AnalysisErrors.Forbidden());
        }

        if (evidenceAccess.Evidence.EvidenceStatus != EvidenceStatus.Verified ||
            evidenceAccess.Evidence.RawDumpDeletionOutcome != DeletionOutcome.NotRequested)
        {
            return ServiceResult<AnalysisStartResponse>.Fail(AnalysisErrors.Conflict(
                "Raw dump unavailable.",
                "Only verified evidence with its raw dump still present can start a new Volatility run."));
        }

        if (await _db.AnalysisRuns
                .AsNoTracking()
                .AnyAsync(
                    run => run.EvidenceId == evidenceId &&
                           (run.AnalysisRunStatus == AnalysisRunStatus.Queued ||
                            run.AnalysisRunStatus == AnalysisRunStatus.Running),
                    cancellationToken)
                .ConfigureAwait(false))
        {
            return ServiceResult<AnalysisStartResponse>.Fail(AnalysisErrors.Conflict(
                "Analysis already active.",
                "Wait for the current analysis run to finish before starting another."));
        }

        var attempt = await _db.AnalysisRuns
            .AsNoTracking()
            .Where(run => run.EvidenceId == evidenceId)
            .Select(run => (int?)run.AttemptNumber)
            .MaxAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.UtcNow.UtcDateTime;
        var run = new AnalysisRun
        {
            EvidenceId = evidenceId,
            InitiatedByUserId = userId,
            AnalysisRunStatus = AnalysisRunStatus.Queued,
            AttemptNumber = (attempt ?? 0) + 1,
            VolatilityToolName = string.Empty,
            VolatilityToolVersion = string.Empty,
            NormalizedSchemaVersion = NormalizationService.SchemaVersion,
            CorrelationId = Truncate(correlationId, 100),
            RawDumpDeletionOutcome = evidenceAccess.Evidence.RawDumpDeletionOutcome,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        JobRecord? job = null;
        var strategy = _db.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);

            _db.AnalysisRuns.Add(run);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            job = NewJob(run, "initial", false, now);

            foreach (var stage in Enum.GetValues<AnalysisStage>())
            {
                _db.AnalysisStageEvents.Add(new AnalysisStageEvent
                {
                    AnalysisRunId = run.Id,
                    Stage = stage,
                    StageStatus = AnalysisStageStatus.Pending,
                    CreatedAtUtc = now,
                });
            }

            _db.JobRecords.Add(job);
            _custody.Record(
                evidenceId,
                CustodyAction.AnalysisStarted,
                userId,
                64 == evidenceAccess.Evidence.IntegrityHash.Length
                    ? evidenceAccess.Evidence.IntegrityHash.ToLowerInvariant()
                    : null,
                $"Analysis run queued with correlation id {Truncate(correlationId, 100)}.");
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            _audit.Record(
                AuditAction.AnalysisStarted,
                evidenceAccess.CaseAccess.Case.WorkspaceId,
                userId,
                AnalysisEntityType,
                run.Id.ToString(CultureInfo.InvariantCulture),
                new { evidenceId, attemptNumber = run.AttemptNumber, correlationId });
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        });

        return ServiceResult<AnalysisStartResponse>.Ok(new AnalysisStartResponse(
            run.Id,
            job!.Id,
            run.AttemptNumber,
            (int)run.AnalysisRunStatus,
            run.CurrentStage is { } stage ? (int)stage : null,
            run.CreatedAtUtc,
            "Analysis queued. Poll the status endpoint for stage and plugin progress."));
    }

    public async Task<ServiceResult<AnalysisStatusResponse>> GetStatusAsync(
        int userId,
        int runId,
        CancellationToken cancellationToken)
    {
        var access = await _analysisAccess
            .FindReadableAsync(userId, runId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<AnalysisStatusResponse>.Fail(AnalysisErrors.NotFound());
        }

        var run = access.Run;
        var stageRows = await _db.AnalysisStageEvents
            .AsNoTracking()
            .Where(stage => stage.AnalysisRunId == runId)
            .OrderBy(stage => stage.Stage)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var stages = stageRows
            .Select(stage => new AnalysisStageResponse(
                (int)stage.Stage,
                (int)stage.StageStatus,
                stage.StartedAtUtc,
                stage.CompletedAtUtc,
                stage.ErrorMessage))
            .ToList();

        var pluginRows = await _db.PluginRuns
            .AsNoTracking()
            .Where(plugin => plugin.AnalysisRunId == runId)
            .OrderBy(plugin => plugin.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var plugins = pluginRows
            .Select(plugin => new PluginRunResponse(
                plugin.Id,
                plugin.PluginName,
                plugin.PluginVersion,
                (int)plugin.PluginRunStatus,
                plugin.ExitCode,
                plugin.DurationMs,
                plugin.RowCount,
                plugin.ErrorMessage))
            .ToList();

        var evidence = access.EvidenceAccess.Evidence;
        var deletion = new RawDumpDeletionResponse(
            evidence.Id,
            run.Id,
            (int)evidence.RawDumpDeletionOutcome,
            evidence.RawDumpDeletionMethod ?? string.Empty,
            evidence.RawDumpDeletionVerification,
            evidence.RawDumpDeletedAtUtc,
            evidence.RawDumpDeletedAtUtc.HasValue);

        return ServiceResult<AnalysisStatusResponse>.Ok(new AnalysisStatusResponse(
            run.Id,
            run.EvidenceId,
            access.EvidenceAccess.CaseAccess.Case.Id,
            run.AttemptNumber,
            (int)run.AnalysisRunStatus,
            run.CurrentStage is { } current ? (int)current : null,
            run.CreatedAtUtc,
            run.StartedAtUtc,
            run.CompletedAtUtc,
            run.FailureReason,
            run.DeterministicScore,
            run.AiBlendedScore,
            ProgressPercent(stages, plugins),
            stages,
            plugins,
            deletion,
            run.VolatilityToolName,
            run.VolatilityToolVersion));
    }

    public async Task<ServiceResult<PagedResult<AnalysisRunSummaryResponse>>> ListAsync(
        int userId,
        int caseId,
        AnalysisListQuery query,
        CancellationToken cancellationToken)
    {
        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<PagedResult<AnalysisRunSummaryResponse>>.Fail(AnalysisErrors.NotFound());
        }

        var page = new PageRequest { Page = query.Page, PageSize = query.PageSize }.Normalized();
        var source = from run in _db.AnalysisRuns.AsNoTracking()
                     join evidence in _db.Evidence.AsNoTracking() on run.EvidenceId equals evidence.Id
                     where evidence.CaseId == caseId
                     select run;

        if (query.Status is { } status)
        {
            source = source.Where(run => run.AnalysisRunStatus == (AnalysisRunStatus)status);
        }

        var total = await source.CountAsync(cancellationToken).ConfigureAwait(false);
        var runs = await source
            .OrderByDescending(run => run.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = runs
            .Select(run => new AnalysisRunSummaryResponse(
                run.Id,
                run.EvidenceId,
                caseId,
                run.AttemptNumber,
                (int)run.AnalysisRunStatus,
                run.CurrentStage.HasValue ? (int)run.CurrentStage.Value : (int?)null,
                run.CreatedAtUtc,
                run.CompletedAtUtc,
                run.DeterministicScore,
                run.AiBlendedScore))
            .ToList();

        return ServiceResult<PagedResult<AnalysisRunSummaryResponse>>.Ok(
            new PagedResult<AnalysisRunSummaryResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<AnalysisResultsResponse>> GetResultsAsync(
        int userId,
        int runId,
        AnalysisResultsQuery query,
        CancellationToken cancellationToken)
    {
        var access = await _analysisAccess
            .FindReadableAsync(userId, runId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<AnalysisResultsResponse>.Fail(AnalysisErrors.NotFound());
        }

        var page = new PageRequest { Page = query.Page, PageSize = query.PageSize }.Normalized();
        IQueryable<NormalizedArtifact> artifacts = _db.NormalizedArtifacts
            .AsNoTracking()
            .Where(artifact => artifact.AnalysisRunId == runId);

        if (query.ArtifactType is { } type)
        {
            artifacts = artifacts.Where(artifact => artifact.ArtifactType == (NormalizedArtifactType)type);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            artifacts = artifacts.Where(artifact =>
                artifact.StableId.StartsWith(term) || artifact.Name.StartsWith(term));
        }

        var artifactRows = await artifacts
            .OrderBy(artifact => artifact.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(artifact => new
            {
                artifact.Id,
                artifact.StableId,
                artifact.ArtifactType,
                artifact.Name,
                artifact.OccurredAtUtc,
                artifact.IsSuspicious,
                artifact.DataJson,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var artifactItems = artifactRows
            .Select(artifact => new NormalizedArtifactResponse(
                artifact.Id,
                artifact.StableId,
                (int)artifact.ArtifactType,
                artifact.Name,
                artifact.OccurredAtUtc,
                artifact.IsSuspicious,
                ReadIndicators(artifact.DataJson),
                artifact.DataJson))
            .ToList();

        var findings = await _db.ForensicFindings
            .AsNoTracking()
            .Where(finding => finding.AnalysisRunId == runId)
            .OrderBy(finding => finding.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var findingItems = findings
            .Select(finding => new AdvisoryFindingResponse(
                finding.Id,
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
                ReadReferences(finding.ProvenanceJson)))
            .ToArray();

        var score = await _db.ScoreVersions
            .AsNoTracking()
            .Where(candidate => candidate.AnalysisRunId == runId && candidate.ForensicFindingId == null && candidate.IsCurrent)
            .OrderByDescending(candidate => candidate.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var response = score is null
            ? null
            : new ScoreResponse(
                score.Version,
                score.DeterministicScore,
                score.AiConfidence,
                score.BlendedScore,
                score.BreakdownJson);

        var aiSummary = await ReadAiSummaryAsync(runId, cancellationToken).ConfigureAwait(false);

        return ServiceResult<AnalysisResultsResponse>.Ok(new AnalysisResultsResponse(
            runId,
            (int)access.Run.AnalysisRunStatus,
            aiSummary,
            artifactItems,
            findingItems,
            response));
    }

    /// <summary>Paged normalized artifacts for one run — feeds the process tree and correlation views.</summary>
    public async Task<ServiceResult<PagedResult<NormalizedArtifactResponse>>> ListArtifactsAsync(
        int userId,
        int runId,
        ArtifactListQuery query,
        CancellationToken cancellationToken)
    {
        var access = await _analysisAccess
            .FindReadableAsync(userId, runId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<PagedResult<NormalizedArtifactResponse>>.Fail(AnalysisErrors.NotFound());
        }

        var page = new PageRequest { Page = query.Page, PageSize = query.PageSize }.Normalized();
        IQueryable<NormalizedArtifact> artifacts = _db.NormalizedArtifacts
            .AsNoTracking()
            .Where(artifact => artifact.AnalysisRunId == runId);

        if (query.ArtifactType is { } type)
        {
            artifacts = artifacts.Where(artifact => artifact.ArtifactType == (NormalizedArtifactType)type);
        }

        if (query.SuspiciousOnly == true)
        {
            artifacts = artifacts.Where(artifact => artifact.IsSuspicious);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            artifacts = artifacts.Where(artifact =>
                artifact.Name.Contains(term) || artifact.StableId.Contains(term));
        }

        var total = await artifacts.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await artifacts
            .OrderBy(artifact => artifact.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(artifact => new
            {
                artifact.Id,
                artifact.StableId,
                artifact.ArtifactType,
                artifact.Name,
                artifact.OccurredAtUtc,
                artifact.IsSuspicious,
                artifact.DataJson,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows
            .Select(artifact => new NormalizedArtifactResponse(
                artifact.Id,
                artifact.StableId,
                (int)artifact.ArtifactType,
                artifact.Name,
                artifact.OccurredAtUtc,
                artifact.IsSuspicious,
                ReadIndicators(artifact.DataJson),
                artifact.DataJson))
            .ToList();

        return ServiceResult<PagedResult<NormalizedArtifactResponse>>.Ok(
            new PagedResult<NormalizedArtifactResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<AnalysisStatusResponse>> CancelAsync(
        int userId,
        int runId,
        CancellationToken cancellationToken)
    {
        var access = await _analysisAccess
            .FindWritableAsync(userId, runId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<AnalysisStatusResponse>.Fail(AnalysisErrors.NotFound());
        }

        if (Array.IndexOf(ActiveStatuses, access.Run.AnalysisRunStatus) < 0)
        {
            return ServiceResult<AnalysisStatusResponse>.Fail(AnalysisErrors.Conflict(
                "Analysis is not active.",
                "Only queued or running analysis can be cancelled."));
        }

        var now = _clock.UtcNow.UtcDateTime;
        access.Run.AnalysisRunStatus = AnalysisRunStatus.Cancelled;
        access.Run.FailureReason = "The analysis was cancelled by an investigator.";
        access.Run.CompletedAtUtc = now;
        access.Run.UpdatedAtUtc = now;

        var jobs = await _db.JobRecords
            .Where(job => job.DeduplicationKey != null &&
                          job.DeduplicationKey.StartsWith($"analysis-run:{runId}:") &&
                          job.JobStatus != JobStatus.Completed &&
                          job.JobStatus != JobStatus.Cancelled)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var job in jobs)
        {
            job.JobStatus = JobStatus.Cancelled;
            job.LeaseOwner = null;
            job.LeaseExpiresAtUtc = null;
            job.CompletedAtUtc = now;
            job.UpdatedAtUtc = now;
        }

        _audit.Record(
            AuditAction.AnalysisFailed,
            access.EvidenceAccess.CaseAccess.Case.WorkspaceId,
            userId,
            AnalysisEntityType,
            runId.ToString(CultureInfo.InvariantCulture),
            new { cancelled = true });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await GetStatusAsync(userId, runId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ServiceResult<AnalysisStartResponse>> RetryAsync(
        int userId,
        int runId,
        CancellationToken cancellationToken)
    {
        var access = await _analysisAccess
            .FindWritableAsync(userId, runId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<AnalysisStartResponse>.Fail(AnalysisErrors.NotFound());
        }

        if (Array.IndexOf(TerminalStatuses, access.Run.AnalysisRunStatus) < 0)
        {
            return ServiceResult<AnalysisStartResponse>.Fail(AnalysisErrors.Conflict(
                "Analysis is still active.",
                "Wait for the current run to reach a terminal state before retrying."));
        }

        var evidence = access.EvidenceAccess.Evidence;
        var retained = await _db.AnalysisOutputs
            .AsNoTracking()
            .AnyAsync(
                output => output.AnalysisRunId == runId &&
                          output.OutputFormat == AnalysisOutputFormat.NormalizedV1 &&
                          output.IsRetained,
                cancellationToken)
            .ConfigureAwait(false);

        if (!retained)
        {
            return ServiceResult<AnalysisStartResponse>.Fail(AnalysisErrors.Conflict(
                "No retained output.",
                "A retry requires retained normalized output. Upload a fresh dump to run Volatility again."));
        }

        var attempt = await _db.AnalysisRuns
            .AsNoTracking()
            .Where(candidate => candidate.EvidenceId == evidence.Id)
            .Select(candidate => (int?)candidate.AttemptNumber)
            .MaxAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.UtcNow.UtcDateTime;
        var correlationId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var retry = new AnalysisRun
        {
            EvidenceId = evidence.Id,
            InitiatedByUserId = userId,
            AnalysisRunStatus = AnalysisRunStatus.Queued,
            AttemptNumber = (attempt ?? 0) + 1,
            VolatilityToolName = access.Run.VolatilityToolName,
            VolatilityToolVersion = access.Run.VolatilityToolVersion,
            NormalizedSchemaVersion = NormalizationService.SchemaVersion,
            CorrelationId = correlationId,
            RawDumpDeletionOutcome = evidence.RawDumpDeletionOutcome,
            RawDumpDeletionAttemptedAtUtc = evidence.RawDumpDeletedAtUtc,
            RawDumpDeletionMethod = evidence.RawDumpDeletionMethod,
            RawDumpDeletionVerification = evidence.RawDumpDeletionVerification,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        JobRecord? job = null;
        var strategy = _db.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);

            _db.AnalysisRuns.Add(retry);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            job = NewJob(retry, $"retry:{retry.AttemptNumber}", true, now);

            foreach (var stage in Enum.GetValues<AnalysisStage>())
            {
                _db.AnalysisStageEvents.Add(new AnalysisStageEvent
                {
                    AnalysisRunId = retry.Id,
                    Stage = stage,
                    StageStatus = AnalysisStageStatus.Pending,
                    CreatedAtUtc = now,
                });
            }

            var outputs = await _db.AnalysisOutputs
                .AsNoTracking()
                .Where(output => output.AnalysisRunId == runId && output.IsRetained)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var output in outputs)
            {
                _db.AnalysisOutputs.Add(new AnalysisOutput
                {
                    AnalysisRunId = retry.Id,
                    OutputFormat = output.OutputFormat,
                    SchemaVersion = output.SchemaVersion,
                    StoragePath = output.StoragePath,
                    Sha256 = output.Sha256,
                    SizeBytes = output.SizeBytes,
                    IsRetained = true,
                    GeneratedAtUtc = output.GeneratedAtUtc,
                    CreatedAtUtc = now,
                });
            }

            var artifacts = await _db.NormalizedArtifacts
                .AsNoTracking()
                .Where(artifact => artifact.AnalysisRunId == runId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var artifact in artifacts)
            {
                _db.NormalizedArtifacts.Add(new NormalizedArtifact
                {
                    AnalysisRunId = retry.Id,
                    StableId = artifact.StableId,
                    ArtifactType = artifact.ArtifactType,
                    Name = artifact.Name,
                    OccurredAtUtc = artifact.OccurredAtUtc,
                    DataJson = artifact.DataJson,
                    IsSuspicious = artifact.IsSuspicious,
                    CreatedAtUtc = now,
                });
            }

            var pluginRuns = await _db.PluginRuns
                .AsNoTracking()
                .Where(plugin => plugin.AnalysisRunId == runId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var plugin in pluginRuns)
            {
                _db.PluginRuns.Add(new PluginRun
                {
                    AnalysisRunId = retry.Id,
                    PluginName = plugin.PluginName,
                    PluginVersion = plugin.PluginVersion,
                    PluginRunStatus = plugin.PluginRunStatus,
                    ExitCode = plugin.ExitCode,
                    DurationMs = plugin.DurationMs,
                    RowCount = plugin.RowCount,
                    OutputPath = plugin.OutputPath,
                    ParametersJson = plugin.ParametersJson,
                    ErrorMessage = plugin.ErrorMessage,
                    CreatedAtUtc = now,
                    StartedAtUtc = plugin.StartedAtUtc,
                    CompletedAtUtc = plugin.CompletedAtUtc,
                });
            }

            _db.JobRecords.Add(job);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            _audit.Record(
                AuditAction.AnalysisStarted,
                access.EvidenceAccess.CaseAccess.Case.WorkspaceId,
                userId,
                AnalysisEntityType,
                retry.Id.ToString(CultureInfo.InvariantCulture),
                new { evidenceId = evidence.Id, attemptNumber = retry.AttemptNumber, reusedOutputRunId = runId });
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        });

        return ServiceResult<AnalysisStartResponse>.Ok(new AnalysisStartResponse(
            retry.Id,
            job!.Id,
            retry.AttemptNumber,
            (int)retry.AnalysisRunStatus,
            null,
            retry.CreatedAtUtc,
            "Retry queued from retained normalized output. No new Volatility run or raw dump was used."));
    }

    public async Task ProcessJobAsync(int jobId, CancellationToken cancellationToken)
    {
        var job = await _db.JobRecords
            .FirstOrDefaultAsync(candidate => candidate.Id == jobId, cancellationToken)
            .ConfigureAwait(false);

        if (job is null || job.JobStatus != JobStatus.Queued)
        {
            return;
        }

        var now = _clock.UtcNow.UtcDateTime;
        job.JobStatus = JobStatus.Leased;
        job.LeaseOwner = Environment.MachineName.Length <= 200 ? Environment.MachineName : Environment.MachineName[..200];
        job.LeaseExpiresAtUtc = now.AddMinutes(5);
        job.StartedAtUtc = now;
        job.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        int runId;
        var reuseNormalized = false;
        try
        {
            using var payload = JsonDocument.Parse(job.PayloadJson);
            runId = payload.RootElement.GetProperty("analysisRunId").GetInt32();
            if (payload.RootElement.TryGetProperty("reuseNormalized", out var reuse))
            {
                reuseNormalized = reuse.GetBoolean();
            }
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            await FinishJobAsync(job, JobStatus.DeadLettered, "Invalid job payload.", cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        try
        {
            await _pipeline.RunAsync(runId, reuseNormalized, cancellationToken).ConfigureAwait(false);
            var run = await _db.AnalysisRuns
                .AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.Id == runId, cancellationToken)
                .ConfigureAwait(false);

            var status = run?.AnalysisRunStatus switch
            {
                AnalysisRunStatus.Cancelled => JobStatus.Cancelled,
                AnalysisRunStatus.Failed => JobStatus.Failed,
                _ => JobStatus.Completed,
            };

            await FinishJobAsync(job, status, null, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await FinishJobAsync(job, JobStatus.Cancelled, null, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            AnalysisLog.JobFailed(_logger, jobId);
            await FinishJobAsync(job, JobStatus.Failed, "The analysis job failed.", CancellationToken.None)
                .ConfigureAwait(false);
        }
    }

    private async Task FinishJobAsync(
        JobRecord job,
        JobStatus status,
        string? error,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;
        job.JobStatus = status;
        job.LastError = error is null ? null : Truncate(error, 500);
        job.LeaseOwner = null;
        job.LeaseExpiresAtUtc = null;
        job.CompletedAtUtc = now;
        job.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static JobRecord NewJob(AnalysisRun run, string suffix, bool reuseNormalized, DateTime now) =>
        new()
        {
            JobType = reuseNormalized ? JobType.Normalization : JobType.VolatilityAnalysis,
            JobStatus = JobStatus.Queued,
            Priority = 0,
            DeduplicationKey = $"analysis-run:{run.Id}:{suffix}",
            PayloadJson = JsonSerializer.Serialize(
                new { analysisRunId = run.Id, reuseNormalized },
                JsonOptions),
            AttemptCount = 1,
            MaxAttempts = 1,
            ScheduledAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

    private static int ProgressPercent(
        List<AnalysisStageResponse> stages,
        List<PluginRunResponse> plugins)
    {
        const int completedStageStatus = 2;
        const int skippedStageStatus = 4;

        var total = stages.Count + plugins.Count;
        if (total == 0)
        {
            return 0;
        }

        var finished = stages.Count(stage =>
                          stage.Status == completedStageStatus || stage.Status == skippedStageStatus) +
                       plugins.Count(plugin => plugin.Status is 2 or 4 or 5 or 6);

        return (int)Math.Clamp(Math.Round(finished * 100d / total, MidpointRounding.AwayFromZero), 0, 100);
    }

    private static string[] ReadReferences(string? provenanceJson)
    {
        if (string.IsNullOrWhiteSpace(provenanceJson))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(provenanceJson);
            if (document.RootElement.TryGetProperty("artifactReferences", out var references) &&
                references.ValueKind == JsonValueKind.Array)
            {
                return references.EnumerateArray()
                    .Where(reference => reference.ValueKind == JsonValueKind.String)
                    .Select(reference => reference.GetString()!)
                    .Take(20)
                    .ToArray();
            }
        }
        catch (JsonException)
        {
            return [];
        }

        return [];
    }

    private static string[] ReadIndicators(string dataJson)
    {
        try
        {
            using var document = JsonDocument.Parse(dataJson);
            if (document.RootElement.TryGetProperty("indicators", out var indicators) &&
                indicators.ValueKind == JsonValueKind.Array)
            {
                return indicators.EnumerateArray()
                    .Where(indicator => indicator.ValueKind == JsonValueKind.String)
                    .Select(indicator => indicator.GetString()!)
                    .ToArray();
            }
        }
        catch (JsonException)
        {
            return [];
        }

        return [];
    }

    private async Task<string?> ReadAiSummaryAsync(
        int runId,
        CancellationToken cancellationToken)
    {
        var json = await _db.AiOutboxRequests
            .AsNoTracking()
            .Where(outbox => outbox.AnalysisRunId == runId && outbox.ResponseJson != null)
            .Select(outbox => outbox.ResponseJson)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (json is null)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("summary", out var summary) &&
                summary.ValueKind == JsonValueKind.String)
            {
                var text = summary.GetString();
                return text is null ? null : Truncate(text, 2000);
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}

internal static class AnalysisErrors
{
    internal static ServiceError NotFound() => new(
        StatusCodes.Status404NotFound,
        "Analysis run not found.",
        "The analysis run does not exist or you do not have access to it.");

    internal static ServiceError Forbidden() => new(
        StatusCodes.Status403Forbidden,
        "Insufficient permissions.",
        "You may not start, cancel or retry this analysis.");

    internal static ServiceError Conflict(string title, string detail) =>
        new(StatusCodes.Status409Conflict, title, detail);
}
