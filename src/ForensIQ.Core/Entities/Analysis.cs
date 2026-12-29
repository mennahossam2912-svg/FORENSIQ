using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>One Volatility processing attempt for one evidence item. Attempts are immutable history.</summary>
public sealed class AnalysisRun : Entity
{
    public int EvidenceId { get; set; }

    public int InitiatedByUserId { get; set; }

    public AnalysisRunStatus AnalysisRunStatus { get; set; }

    public int AttemptNumber { get; set; }

    public string VolatilityToolName { get; set; } = string.Empty;

    public string VolatilityToolVersion { get; set; } = string.Empty;

    public string NormalizedSchemaVersion { get; set; } = string.Empty;

    public string? CorrelationId { get; set; }

    public int? DeterministicScore { get; set; }

    public int? AiBlendedScore { get; set; }

    /// <summary>Current stage for the Analysis Status screen; null before the pipeline starts.</summary>
    public AnalysisStage? CurrentStage { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string? FailureReason { get; set; }

    public DateTime? RawDumpDeletionAttemptedAtUtc { get; set; }

    public DeletionOutcome RawDumpDeletionOutcome { get; set; }

    public string? RawDumpDeletionMethod { get; set; }

    public string? RawDumpDeletionVerification { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Append-only-per-run history of the five analysis stages. Drives real timestamps and errors on the
/// Analysis Status screen; progress is derived from these rows and plugin statuses, never stored as a
/// fake percentage.
/// </summary>
public sealed class AnalysisStageEvent : Entity
{
    public int AnalysisRunId { get; set; }

    public AnalysisStage Stage { get; set; }

    public AnalysisStageStatus StageStatus { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Per-plugin execution record so progress and failures are never faked.</summary>
public sealed class PluginRun : Entity
{
    public int AnalysisRunId { get; set; }

    public string PluginName { get; set; } = string.Empty;

    public string PluginVersion { get; set; } = string.Empty;

    public PluginRunStatus PluginRunStatus { get; set; }

    public int? ExitCode { get; set; }

    public long? DurationMs { get; set; }

    public int? RowCount { get; set; }

    public string? OutputPath { get; set; }

    public string? ParametersJson { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}

/// <summary>
/// Retained Volatility JSON or normalized <c>forensiq.normalized.v1</c> file. Only the reference and
/// hash are stored; the bytes live in protected storage.
/// </summary>
public sealed class AnalysisOutput : Entity
{
    public int AnalysisRunId { get; set; }

    public AnalysisOutputFormat OutputFormat { get; set; }

    public string SchemaVersion { get; set; } = string.Empty;

    public string StoragePath { get; set; } = string.Empty;

    public string Sha256 { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public bool IsRetained { get; set; } = true;

    public string? AiResponseReference { get; set; }

    public DateTime GeneratedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// One normalized artifact (process, connection, module, registry key, service, driver, ...).
/// The <see cref="DataJson"/> payload is validated against the versioned normalized schema.
/// </summary>
public sealed class NormalizedArtifact : LongEntity
{
    public int AnalysisRunId { get; set; }

    /// <summary>Stable identifier assigned by the normalizer, unique inside one run.</summary>
    public string StableId { get; set; } = string.Empty;

    public NormalizedArtifactType ArtifactType { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateTime? OccurredAtUtc { get; set; }

    public string DataJson { get; set; } = "{}";

    public bool IsSuspicious { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
