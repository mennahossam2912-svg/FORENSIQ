using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>
/// AI-proposed or rule-derived finding. Advisory until a human investigator verifies it; AI never
/// auto-confirms a finding.
/// </summary>
public sealed class ForensicFinding : Entity
{
    public int InvestigationId { get; set; }

    public int? AnalysisRunId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public FindingSeverity Severity { get; set; }

    /// <summary>Deterministic rule score, 0-100. Primary explainable score.</summary>
    public int RiskScore { get; set; }

    public int? AiConfidence { get; set; }

    public int? AiScore { get; set; }

    public VerificationStatus VerificationStatus { get; set; }

    public string? AttackTechniqueId { get; set; }

    public string? AttackTactic { get; set; }

    public string ScoreBreakdownJson { get; set; } = "{}";

    public string? ProvenanceJson { get; set; }

    /// <summary>Stable key used to avoid duplicate findings within one run.</summary>
    public string? DeduplicationKey { get; set; }

    public int? CreatedByUserId { get; set; }

    public int? VerifiedByUserId { get; set; }

    public DateTime? VerifiedAtUtc { get; set; }

    public string? VerificationNote { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

/// <summary>Junction linking a finding to the evidence items whose artifacts support it.</summary>
public sealed class FindingEvidence : Entity
{
    public int ForensicFindingId { get; set; }

    public int EvidenceId { get; set; }

    /// <summary>Stable normalized artifact id (or plugin row key) that supports the finding.</summary>
    public string? ArtifactReference { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Immutable score computation snapshot for one run (and optionally one finding).</summary>
public sealed class ScoreVersion : Entity
{
    public int AnalysisRunId { get; set; }

    public int? ForensicFindingId { get; set; }

    public string Version { get; set; } = string.Empty;

    public int DeterministicScore { get; set; }

    public int? AiConfidence { get; set; }

    public int BlendedScore { get; set; }

    public string BreakdownJson { get; set; } = "{}";

    public bool IsCurrent { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Indicator of compromise extracted from a finding or normalized artifact.</summary>
public sealed class IocItem : Entity
{
    public int InvestigationId { get; set; }

    public IocType IocType { get; set; }

    public string Value { get; set; } = string.Empty;

    public string NormalizedValue { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsMalicious { get; set; }

    public string? EnrichmentJson { get; set; }

    public int? CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
