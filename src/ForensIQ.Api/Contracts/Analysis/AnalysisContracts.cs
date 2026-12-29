using ForensIQ.Api.Contracts.Evidence;

namespace ForensIQ.Api.Contracts.Analysis;

public sealed record StartAnalysisRequest(string? Note);

public sealed record AnalysisStartResponse(
    int AnalysisRunId,
    int JobId,
    int AttemptNumber,
    int Status,
    int? CurrentStage,
    DateTime CreatedAtUtc,
    string Message);

public sealed record AnalysisRunSummaryResponse(
    int AnalysisRunId,
    int EvidenceId,
    int CaseId,
    int AttemptNumber,
    int Status,
    int? CurrentStage,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc,
    int? DeterministicScore,
    int? AiBlendedScore);

public sealed record AnalysisListQuery
{
    public int? Status { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record AnalysisStageResponse(
    int Stage,
    int Status,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    string? ErrorMessage);

public sealed record PluginRunResponse(
    int PluginRunId,
    string PluginName,
    string PluginVersion,
    int Status,
    int? ExitCode,
    long? DurationMs,
    int? RowCount,
    string? ErrorMessage);

public sealed record AnalysisStatusResponse(
    int AnalysisRunId,
    int EvidenceId,
    int CaseId,
    int AttemptNumber,
    int Status,
    int? CurrentStage,
    DateTime CreatedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    string? FailureReason,
    int? DeterministicScore,
    int? AiBlendedScore,
    int ProgressPercent,
    IReadOnlyList<AnalysisStageResponse> Stages,
    IReadOnlyList<PluginRunResponse> Plugins,
    RawDumpDeletionResponse RawDumpDeletion,
    string VolatilityToolName,
    string VolatilityToolVersion);

public sealed record NormalizedArtifactResponse(
    long ArtifactId,
    string StableId,
    int ArtifactType,
    string Name,
    DateTime? OccurredAtUtc,
    bool IsSuspicious,
    IReadOnlyList<string> Indicators,
    string DataJson);

public sealed record AdvisoryFindingResponse(
    int FindingId,
    string Title,
    string Description,
    string Category,
    int Severity,
    int RiskScore,
    int? AiConfidence,
    int? AiScore,
    int VerificationStatus,
    string? AttackTechniqueId,
    string? AttackTactic,
    IReadOnlyList<string> EvidenceReferences);

public sealed record ScoreResponse(
    string Version,
    int DeterministicScore,
    int? AiConfidence,
    int BlendedScore,
    string BreakdownJson);

public sealed record AnalysisResultsResponse(
    int AnalysisRunId,
    int Status,
    string? AiSummary,
    IReadOnlyList<NormalizedArtifactResponse> Artifacts,
    IReadOnlyList<AdvisoryFindingResponse> Findings,
    ScoreResponse? Score);

public sealed record AnalysisResultsQuery
{
    public int? ArtifactType { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

/// <summary>Paged normalized-artifact listing for the process tree, graph and search views.</summary>
public sealed record ArtifactListQuery
{
    public int? ArtifactType { get; init; }

    /// <summary>When true, only artifacts flagged suspicious by the normalizer are returned.</summary>
    public bool? SuspiciousOnly { get; init; }

    /// <summary>Case-insensitive substring match on artifact name or stable id.</summary>
    public string? Search { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 100;
}
