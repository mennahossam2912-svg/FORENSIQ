using System.Globalization;
using System.Text.Json;
using ForensIQ.Api.Logging;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Integrations;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ForensIQ.Api.Services;

/// <summary>
/// Executes the five recorded analysis stages. Progress is derived from stage events and plugin rows;
/// no percentage is stored. The terminal <c>finally</c> always attempts raw-dump deletion with a fresh
/// timeout token so request or host cancellation cannot skip cleanup.
/// </summary>
public sealed class AnalysisPipelineService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly IVolatilityRunner _volatility;
    private readonly IEvidenceStorage _storage;
    private readonly IOptions<AnalysisOptions> _analysisOptions;
    private readonly NormalizationService _normalization;
    private readonly AiCorrelationService _ai;
    private readonly ScoringService _scoring;
    private readonly RawDumpDeletionService _deletion;
    private readonly AuditService _audit;
    private readonly CustodyService _custody;
    private readonly IClock _clock;
    private readonly ILogger<AnalysisPipelineService> _logger;

    public AnalysisPipelineService(
        AppDbContext db,
        IVolatilityRunner volatility,
        IEvidenceStorage storage,
        IOptions<AnalysisOptions> analysisOptions,
        NormalizationService normalization,
        AiCorrelationService ai,
        ScoringService scoring,
        RawDumpDeletionService deletion,
        AuditService audit,
        CustodyService custody,
        IClock clock,
        ILogger<AnalysisPipelineService> logger)
    {
        _db = db;
        _volatility = volatility;
        _storage = storage;
        _analysisOptions = analysisOptions;
        _normalization = normalization;
        _ai = ai;
        _scoring = scoring;
        _deletion = deletion;
        _audit = audit;
        _custody = custody;
        _clock = clock;
        _logger = logger;
    }

    public async Task RunAsync(
        int runId,
        bool reuseNormalized,
        CancellationToken cancellationToken)
    {
        using var cleanupCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cleanupToken = cleanupCts.Token;

        AnalysisRun? run = null;
        AnalysisStage? activeStage = null;
        var completed = false;
        var warning = false;

        try
        {
            run = await _db.AnalysisRuns
                .FirstOrDefaultAsync(candidate => candidate.Id == runId, cancellationToken)
                .ConfigureAwait(false);

            if (run is null)
            {
                return;
            }

            var evidence = await _db.Evidence
                .FirstOrDefaultAsync(candidate => candidate.Id == run.EvidenceId, cancellationToken)
                .ConfigureAwait(false);

            if (evidence is null)
            {
                throw new InvalidOperationException("Evidence for this analysis run is unavailable.");
            }

            activeStage = AnalysisStage.EvidenceValidation;
            await StartStageAsync(run, activeStage.Value, cancellationToken).ConfigureAwait(false);

            if (reuseNormalized)
            {
                var retained = await _db.AnalysisOutputs
                    .AsNoTracking()
                    .AnyAsync(
                        candidate => candidate.AnalysisRunId == run.Id &&
                                     candidate.OutputFormat == AnalysisOutputFormat.NormalizedV1 &&
                                     candidate.IsRetained,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (!retained)
                {
                    throw new InvalidOperationException("No retained normalized output is available for this retry.");
                }
            }
            else if (evidence.EvidenceStatus != EvidenceStatus.Verified || !_storage.Exists(evidence.StoragePath))
            {
                throw new InvalidOperationException("Only verified evidence with an available raw dump can be analysed.");
            }

            await EndStageAsync(run, activeStage.Value, AnalysisStageStatus.Completed, null, cancellationToken)
                .ConfigureAwait(false);

            var volatilityResult = await RunVolatilityStagesAsync(
                    run,
                    evidence,
                    reuseNormalized,
                    cancellationToken)
                .ConfigureAwait(false);

            activeStage = AnalysisStage.ResultNormalization;
            await StartStageAsync(run, activeStage.Value, cancellationToken).ConfigureAwait(false);
            var document = await _normalization
                .NormalizeAsync(run, volatilityResult, cancellationToken)
                .ConfigureAwait(false);
            await EndStageAsync(run, activeStage.Value, AnalysisStageStatus.Completed, null, cancellationToken)
                .ConfigureAwait(false);

            var pluginStates = await LoadPluginStatesAsync(run.Id, cancellationToken).ConfigureAwait(false);
            if (pluginStates.Any(plugin =>
                    string.Equals(plugin.Status, "Failed", StringComparison.Ordinal) ||
                    string.Equals(plugin.Status, "TimedOut", StringComparison.Ordinal)))
            {
                warning = true;
            }

            activeStage = AnalysisStage.Completion;
            await StartStageAsync(run, activeStage.Value, cancellationToken).ConfigureAwait(false);
            var ai = await _ai
                .SubmitAsync(run, evidence.CaseId, document, cancellationToken)
                .ConfigureAwait(false);

            if (ai.Rejected)
            {
                warning = true;
            }

            var aiConfidence = MaxAiConfidence(ai.Response);
            var score = ScoringService.Compute(document.Artifacts, pluginStates, aiConfidence);
            await _scoring.ApplyRunScoreAsync(run, score, cancellationToken).ConfigureAwait(false);
            await CreateFindingsAsync(
                    run,
                    evidence,
                    document,
                    score,
                    ai,
                    cancellationToken)
                .ConfigureAwait(false);

            run.DeterministicScore = score.DeterministicScore;
            run.AiBlendedScore = score.BlendedScore;
            run.AnalysisRunStatus = warning
                ? AnalysisRunStatus.CompletedWithWarnings
                : AnalysisRunStatus.Completed;
            run.CompletedAtUtc = _clock.UtcNow.UtcDateTime;
            run.CurrentStage = null;
            run.UpdatedAtUtc = run.CompletedAtUtc.Value;

            await EndStageAsync(
                    run,
                    activeStage.Value,
                    AnalysisStageStatus.Completed,
                    warning ? "The analysis completed with documented warnings." : null,
                    cancellationToken)
                .ConfigureAwait(false);

            _audit.Record(
                AuditAction.AnalysisCompleted,
                await WorkspaceIdForCaseAsync(evidence.CaseId, cleanupToken).ConfigureAwait(false),
                run.InitiatedByUserId,
                "AnalysisRun",
                run.Id.ToString(CultureInfo.InvariantCulture),
                new { status = run.AnalysisRunStatus.ToString(), score = score.DeterministicScore });

            _custody.Record(
                evidence.Id,
                CustodyAction.AnalysisCompleted,
                run.InitiatedByUserId,
                NormalizeHash(evidence.IntegrityHash),
                $"Analysis run {run.Id} reached {run.AnalysisRunStatus}.");

            AddNotification(run, evidence, warning);
            await _db.SaveChangesAsync(cleanupToken).ConfigureAwait(false);
            completed = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            AnalysisLog.StageFailed(_logger, runId);
            if (run is not null && activeStage is { } stage)
            {
                await EndStageAsync(
                        run,
                        stage,
                        AnalysisStageStatus.Failed,
                        "The analysis was cancelled.",
                        cleanupToken)
                    .ConfigureAwait(false);
            }

            await MarkTerminalAsync(
                    run,
                    AnalysisRunStatus.Cancelled,
                    "The analysis was cancelled.",
                    cleanupToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            AnalysisLog.PipelineFailed(_logger, runId, exception);
            if (run is not null && activeStage is { } stage)
            {
                await EndStageAsync(
                        run,
                        stage,
                        AnalysisStageStatus.Failed,
                        "The analysis stage failed.",
                        cleanupToken)
                    .ConfigureAwait(false);
            }

            await MarkTerminalAsync(
                    run,
                    AnalysisRunStatus.Failed,
                    "The analysis failed. No raw dump or untrusted integration output is included in this record.",
                    cleanupToken)
                .ConfigureAwait(false);
        }
        finally
        {
            if (run is not null)
            {
                await DeleteRawDumpAsync(run, cleanupToken).ConfigureAwait(false);

                if (!completed)
                {
                    _audit.Record(
                        AuditAction.AnalysisFailed,
                        await WorkspaceIdForEvidenceAsync(run.EvidenceId, cleanupToken).ConfigureAwait(false),
                        run.InitiatedByUserId,
                        "AnalysisRun",
                        run.Id.ToString(CultureInfo.InvariantCulture),
                        new { terminalStatus = run.AnalysisRunStatus.ToString() });
                    await _db.SaveChangesAsync(cleanupToken).ConfigureAwait(false);
                }
            }
        }
    }

    private async Task<VolatilityRunResult?> RunVolatilityStagesAsync(
        AnalysisRun run,
        Evidence evidence,
        bool reuseNormalized,
        CancellationToken cancellationToken)
    {
        if (reuseNormalized)
        {
            await StartStageAsync(run, AnalysisStage.VolatilityAnalysis, cancellationToken).ConfigureAwait(false);
            await EndStageAsync(
                    run,
                    AnalysisStage.VolatilityAnalysis,
                    AnalysisStageStatus.Skipped,
                    "Retained outputs were reused; a new Volatility run requires a fresh upload.",
                    cancellationToken)
                .ConfigureAwait(false);

            await StartStageAsync(run, AnalysisStage.ArtifactExtraction, cancellationToken).ConfigureAwait(false);
            await EndStageAsync(run, AnalysisStage.ArtifactExtraction, AnalysisStageStatus.Completed, null, cancellationToken)
                .ConfigureAwait(false);
            return null;
        }

        await StartStageAsync(run, AnalysisStage.VolatilityAnalysis, cancellationToken).ConfigureAwait(false);
        var request = new VolatilityRunRequest(
            run.Id,
            evidence.Id,
            evidence.CaseId,
            run.CorrelationId ?? string.Empty,
            evidence.StoragePath,
            evidence.IntegrityHash,
            _analysisOptions.Value.ParsePlugins());

        var result = await _volatility.RunAsync(request, cancellationToken).ConfigureAwait(false);
        await EndStageAsync(run, AnalysisStage.VolatilityAnalysis, AnalysisStageStatus.Completed, null, cancellationToken)
            .ConfigureAwait(false);

        await StartStageAsync(run, AnalysisStage.ArtifactExtraction, cancellationToken).ConfigureAwait(false);
        await PersistPluginRunsAsync(run, result.Plugins, cancellationToken).ConfigureAwait(false);
        run.VolatilityToolName = result.ToolName;
        run.VolatilityToolVersion = result.ToolVersion;
        await EndStageAsync(run, AnalysisStage.ArtifactExtraction, AnalysisStageStatus.Completed, null, cancellationToken)
            .ConfigureAwait(false);

        return result;
    }

    private async Task PersistPluginRunsAsync(
        AnalysisRun run,
        IReadOnlyList<VolatilityPluginOutput> plugins,
        CancellationToken cancellationToken)
    {
        if (await _db.PluginRuns
                .AnyAsync(candidate => candidate.AnalysisRunId == run.Id, cancellationToken)
                .ConfigureAwait(false))
        {
            return;
        }

        var now = _clock.UtcNow.UtcDateTime;
        _db.PluginRuns.AddRange(plugins.Select(plugin => new PluginRun
        {
            AnalysisRunId = run.Id,
            PluginName = Truncate(plugin.PluginName, 100),
            PluginVersion = Truncate(plugin.PluginVersion, 32),
            PluginRunStatus = plugin.Status,
            ExitCode = plugin.ExitCode,
            DurationMs = plugin.DurationMs,
            RowCount = plugin.RowCount,
            OutputPath = plugin.OutputPath is null ? null : Truncate(plugin.OutputPath, 400),
            ParametersJson = "{}",
            ErrorMessage = plugin.ErrorMessage is null ? null : Truncate(plugin.ErrorMessage, 500),
            CreatedAtUtc = now,
            StartedAtUtc = now,
            CompletedAtUtc = plugin.Status is PluginRunStatus.Completed or PluginRunStatus.Failed or PluginRunStatus.TimedOut
                ? now
                : null,
        }));

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<NormalizedPluginRecord>> LoadPluginStatesAsync(
        int runId,
        CancellationToken cancellationToken)
    {
        return await _db.PluginRuns
            .AsNoTracking()
            .Where(plugin => plugin.AnalysisRunId == runId)
            .OrderBy(plugin => plugin.Id)
            .Select(plugin => new NormalizedPluginRecord(
                plugin.PluginName,
                plugin.PluginVersion,
                plugin.PluginRunStatus.ToString(),
                plugin.ExitCode,
                plugin.RowCount ?? 0,
                plugin.ErrorMessage))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task CreateFindingsAsync(
        AnalysisRun run,
        Evidence evidence,
        NormalizedDocument document,
        ScoreComputation score,
        AiSubmissionResult ai,
        CancellationToken cancellationToken)
    {
        var caseDetails = await _db.Cases
            .AsNoTracking()
            .Where(candidate => candidate.Id == evidence.CaseId)
            .Select(candidate => new { candidate.Title, candidate.WorkspaceId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var investigation = await _db.Investigations
            .FirstOrDefaultAsync(candidate => candidate.CaseId == evidence.CaseId, cancellationToken)
            .ConfigureAwait(false);

        if (investigation is null)
        {
            var now = _clock.UtcNow.UtcDateTime;
            investigation = new Investigation
            {
                CaseId = evidence.CaseId,
                Title = Truncate(caseDetails?.Title ?? $"Case {evidence.CaseId}", 200),
                InvestigationStatus = InvestigationStatus.Active,
                CreatedByUserId = run.InitiatedByUserId,
                StartedAtUtc = now,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            _db.Investigations.Add(investigation);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        const string referencePrefix = "artifact:";
        var suggestions = ai.Response?.Findings ?? [];
        if (suggestions.Count > 0)
        {
            foreach (var suggestion in suggestions)
            {
                var references = suggestion.EvidenceReferences
                    .Select(reference => reference[referencePrefix.Length..])
                    .ToArray();
                var referenced = document.Artifacts
                    .Where(artifact => ContainsId(references, artifact.StableId))
                    .ToArray();

                var findingScore = ScoringService.Compute(referenced, [], ToConfidence(suggestion.Confidence));
                var deduplicationKey = $"ai:{run.Id}:{suggestion.LocalId}";
                if (await ExistsAsync(run.Id, deduplicationKey, cancellationToken).ConfigureAwait(false))
                {
                    continue;
                }

                var finding = new ForensicFinding
                {
                    InvestigationId = investigation.Id,
                    AnalysisRunId = run.Id,
                    Title = Truncate(suggestion.Title, 300),
                    Description = Truncate(suggestion.Description, 4000),
                    Category = Truncate(suggestion.Category, 100),
                    Severity = Enum.Parse<FindingSeverity>(suggestion.Severity),
                    RiskScore = findingScore.DeterministicScore,
                    AiConfidence = ToConfidence(suggestion.Confidence),
                    AiScore = findingScore.AiScore,
                    VerificationStatus = VerificationStatus.Pending,
                    AttackTechniqueId = suggestion.AttackTechniqueId is null
                        ? null
                        : Truncate(suggestion.AttackTechniqueId, 20),
                    AttackTactic = suggestion.AttackTactic is null ? null : Truncate(suggestion.AttackTactic, 100),
                    ScoreBreakdownJson = findingScore.BreakdownJson,
                    ProvenanceJson = BuildProvenance(
                        run,
                        ai,
                        suggestion.EvidenceReferences,
                        ai.Response!.Summary,
                        suggestion.LocalId),
                    DeduplicationKey = Truncate(deduplicationKey, 200),
                    CreatedAtUtc = _clock.UtcNow.UtcDateTime,
                    UpdatedAtUtc = _clock.UtcNow.UtcDateTime,
                };

                _db.ForensicFindings.Add(finding);
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _db.ScoreVersions.Add(_scoring.CreateFindingScore(run, finding.Id, findingScore));
                AddFindingEvidence(finding, evidence.Id, suggestion.EvidenceReferences);
            }

            return;
        }

        var deterministicArtifacts = document.Artifacts
            .Where(artifact => artifact.IsSuspicious && artifact.Indicators.Count > 0)
            .Take(20)
            .ToArray();

        foreach (var artifact in deterministicArtifacts)
        {
            var deduplicationKey = $"rule:{run.Id}:{artifact.StableId}";

            if (await ExistsAsync(run.Id, deduplicationKey, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            var findingScore = ScoringService.Compute([artifact], [], null);
            var references = new[] { $"artifact:{artifact.StableId}" };
            var finding = new ForensicFinding
            {
                InvestigationId = investigation.Id,
                AnalysisRunId = run.Id,
                Title = Truncate($"Suspicious artifact: {artifact.Name}", 300),
                Description = Truncate(
                    $"The normalized {artifact.ArtifactType} artifact matched documented indicator(s): " +
                    string.Join(", ", artifact.Indicators) + ". Advisor review is required; this is not a confirmed compromise.",
                    4000),
                Category = Truncate(artifact.ArtifactType, 100),
                Severity = findingScore.Severity,
                RiskScore = findingScore.DeterministicScore,
                VerificationStatus = VerificationStatus.Pending,
                ScoreBreakdownJson = findingScore.BreakdownJson,
                ProvenanceJson = BuildProvenance(
                    run,
                    ai,
                    references,
                    "Deterministic rule finding; AI interpretation was unavailable or returned no advisory findings.",
                    artifact.StableId),
                DeduplicationKey = Truncate(deduplicationKey, 200),
                CreatedAtUtc = _clock.UtcNow.UtcDateTime,
                UpdatedAtUtc = _clock.UtcNow.UtcDateTime,
            };

            _db.ForensicFindings.Add(finding);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _db.ScoreVersions.Add(_scoring.CreateFindingScore(run, finding.Id, findingScore));
            AddFindingEvidence(finding, evidence.Id, references);
        }
    }

    private async Task<bool> ExistsAsync(
        int runId,
        string deduplicationKey,
        CancellationToken cancellationToken) =>
        await _db.ForensicFindings
            .AsNoTracking()
            .AnyAsync(
                finding => finding.AnalysisRunId == runId && finding.DeduplicationKey == deduplicationKey,
                cancellationToken)
            .ConfigureAwait(false);

    private void AddFindingEvidence(
        ForensicFinding finding,
        int evidenceId,
        IReadOnlyList<string> references)
    {
        var artifactReference = references.Count == 0 ? null : references[0];
        _db.FindingEvidence.Add(new FindingEvidence
        {
            ForensicFindingId = finding.Id,
            EvidenceId = evidenceId,
            ArtifactReference = artifactReference is null ? null : Truncate(artifactReference, 200),
            CreatedAtUtc = _clock.UtcNow.UtcDateTime,
        });
    }

    private static string BuildProvenance(
        AnalysisRun run,
        AiSubmissionResult ai,
        IReadOnlyList<string> references,
        string summary,
        string localId)
    {
        return JsonSerializer.Serialize(
            new
            {
                scoreVersion = ScoringService.Version,
                analysisRunId = run.Id,
                evidenceId = run.EvidenceId,
                correlationId = run.CorrelationId,
                normalizedSchemaVersion = NormalizationService.SchemaVersion,
                artifactReferences = references,
                outboxRequestId = ai.OutboxRequestId,
                aiContractVersion = AiCorrelationService.ContractVersion,
                aiRejected = ai.Rejected,
                aiFailureCategory = ai.FailureCategory,
                advisoryLocalId = localId,
                summary = Truncate(summary, 2000),
            },
            JsonOptions);
    }

    private async Task MarkTerminalAsync(
        AnalysisRun? run,
        AnalysisRunStatus status,
        string failureReason,
        CancellationToken cancellationToken)
    {
        if (run is null)
        {
            return;
        }

        run.AnalysisRunStatus = status;
        run.FailureReason = Truncate(failureReason, 500);
        run.CompletedAtUtc = _clock.UtcNow.UtcDateTime;
        run.CurrentStage = null;
        run.UpdatedAtUtc = run.CompletedAtUtc.Value;

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task StartStageAsync(
        AnalysisRun run,
        AnalysisStage stage,
        CancellationToken cancellationToken)
    {
        var eventRow = await GetStageEventAsync(run.Id, stage, cancellationToken).ConfigureAwait(false);
        var now = _clock.UtcNow.UtcDateTime;
        eventRow.StageStatus = AnalysisStageStatus.Running;
        eventRow.StartedAtUtc = now;
        eventRow.CompletedAtUtc = null;
        eventRow.ErrorMessage = null;
        run.CurrentStage = stage;
        run.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task EndStageAsync(
        AnalysisRun run,
        AnalysisStage stage,
        AnalysisStageStatus status,
        string? message,
        CancellationToken cancellationToken)
    {
        var eventRow = await GetStageEventAsync(run.Id, stage, cancellationToken).ConfigureAwait(false);
        var now = _clock.UtcNow.UtcDateTime;
        eventRow.StageStatus = status;
        eventRow.StartedAtUtc ??= now;
        eventRow.CompletedAtUtc = status is AnalysisStageStatus.Running ? null : now;
        eventRow.ErrorMessage = message is null ? null : Truncate(message, 500);
        run.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<AnalysisStageEvent> GetStageEventAsync(
        int runId,
        AnalysisStage stage,
        CancellationToken cancellationToken)
    {
        var eventRow = await _db.AnalysisStageEvents
            .FirstOrDefaultAsync(candidate => candidate.AnalysisRunId == runId && candidate.Stage == stage, cancellationToken)
            .ConfigureAwait(false);

        if (eventRow is not null)
        {
            return eventRow;
        }

        eventRow = new AnalysisStageEvent
        {
            AnalysisRunId = runId,
            Stage = stage,
            StageStatus = AnalysisStageStatus.Pending,
            CreatedAtUtc = _clock.UtcNow.UtcDateTime,
        };
        _db.AnalysisStageEvents.Add(eventRow);
        return eventRow;
    }

    private async Task DeleteRawDumpAsync(AnalysisRun run, CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var attempt = await _deletion
                .DeleteAsync(
                    run.EvidenceId,
                    run.Id,
                    "AnalysisPipeline",
                    run.InitiatedByUserId,
                    timeout.Token)
                .ConfigureAwait(false);

            if (attempt.Outcome != DeletionOutcome.Succeeded)
            {
                AnalysisLog.CleanupFailed(_logger, run.Id);
            }
        }
        catch (Exception exception)
        {
            AnalysisLog.CleanupFailed(_logger, run.Id, exception);
        }
    }

    private void AddNotification(AnalysisRun run, Evidence evidence, bool warning)
    {
        var type = warning ? NotificationType.AnalysisCompletedWithWarnings : NotificationType.AnalysisCompleted;
        _db.Notifications.Add(new Notification
        {
            UserId = run.InitiatedByUserId,
            WorkspaceId = null,
            Type = type,
            Title = warning ? "Analysis completed with warnings" : "Analysis completed",
            Body = $"Analysis for evidence {evidence.Id} reached {run.AnalysisRunStatus}.",
            TargetType = "AnalysisRun",
            TargetId = run.Id.ToString(CultureInfo.InvariantCulture),
            IsRead = false,
            CreatedAtUtc = _clock.UtcNow.UtcDateTime,
        });
    }

    private async Task<int?> WorkspaceIdForCaseAsync(int caseId, CancellationToken cancellationToken) =>
        await _db.Cases
            .AsNoTracking()
            .Where(candidate => candidate.Id == caseId)
            .Select(candidate => (int?)candidate.WorkspaceId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    private async Task<int?> WorkspaceIdForEvidenceAsync(int evidenceId, CancellationToken cancellationToken) =>
        await (
                from evidence in _db.Evidence.AsNoTracking()
                join @case in _db.Cases.AsNoTracking() on evidence.CaseId equals @case.Id
                where evidence.Id == evidenceId
                select (int?)@case.WorkspaceId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    private static int? MaxAiConfidence(AiCorrelationResponse? response)
    {
        if (response is null || response.Findings.Count == 0)
        {
            return null;
        }

        var max = response.Findings.Max(finding => finding.Confidence);
        return (int)Math.Round(max * 100, MidpointRounding.AwayFromZero);
    }

    private static int? ToConfidence(decimal confidence) =>
        (int)Math.Round(confidence * 100, MidpointRounding.AwayFromZero);

    private static string? NormalizeHash(string? value) =>
        value is { Length: 64 } ? value.ToLowerInvariant() : null;

    private static bool ContainsId(string[] ids, string id)
    {
        foreach (var candidate in ids)
        {
            if (string.Equals(candidate, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
