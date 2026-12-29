using System.Text.Json;
using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Integrations;

/// <summary>Input to one Volatility processing attempt. Raw dump bytes stay in protected storage.</summary>
public sealed record VolatilityRunRequest(
    int AnalysisRunId,
    int EvidenceId,
    int CaseId,
    string CorrelationId,
    string StoragePath,
    string IntegrityHash,
    IReadOnlyList<string> PluginNames);

/// <summary>One normalized artifact produced by a plugin before schema validation.</summary>
public sealed record NormalizedArtifactData(
    string StableId,
    NormalizedArtifactType ArtifactType,
    string Name,
    DateTime? OccurredAtUtc,
    string DataJson,
    bool IsSuspicious,
    IReadOnlyList<string> Indicators);

/// <summary>One plugin result row persisted in PluginRuns.</summary>
public sealed record VolatilityPluginOutput(
    string PluginName,
    string PluginVersion,
    PluginRunStatus Status,
    int? ExitCode,
    long? DurationMs,
    int RowCount,
    string? OutputPath,
    string? ErrorMessage,
    IReadOnlyList<NormalizedArtifactData> Artifacts);

/// <summary>Terminal result of one Volatility attempt, including retained raw output bytes as JSON text.</summary>
public sealed record VolatilityRunResult(
    string ToolName,
    string ToolVersion,
    IReadOnlyList<VolatilityPluginOutput> Plugins,
    string RawJson);

/// <summary>Normalized artifact projection sent to the advisory AI correlation provider.</summary>
public sealed record AiArtifactInput(
    string StableId,
    NormalizedArtifactType ArtifactType,
    string Name,
    bool IsSuspicious,
    IReadOnlyList<string> Indicators,
    JsonElement Data);

/// <summary>Request envelope defined by docs/AI_API_CONTRACT.md.</summary>
public sealed record AiCorrelationRequest(
    string SchemaVersion,
    string CorrelationId,
    int AnalysisRunId,
    int EvidenceId,
    int CaseId,
    string NormalizedSchemaVersion,
    string Model,
    IReadOnlyList<AiArtifactInput> Artifacts);

/// <summary>One advisory finding suggestion. It is never stored as a confirmed finding.</summary>
public sealed record AiFindingSuggestion(
    string LocalId,
    string Title,
    string Description,
    string Category,
    string Severity,
    decimal Confidence,
    string? AttackTechniqueId,
    string? AttackTactic,
    IReadOnlyList<string> EvidenceReferences);

/// <summary>Response envelope defined by docs/AI_API_CONTRACT.md.</summary>
public sealed record AiCorrelationResponse(
    string SchemaVersion,
    string CorrelationId,
    string Model,
    string Summary,
    IReadOnlyList<AiFindingSuggestion> Findings);
