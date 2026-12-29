namespace ForensIQ.Api.Contracts.Findings;

/// <summary>
/// One finding with its human review state. EvidenceReferences are normalized-artifact
/// stable ids (artifact:&lt;stableId&gt;) plus evidence ids, never raw URLs.
/// </summary>
public sealed record CaseFindingResponse(
    int FindingId,
    int CaseId,
    int InvestigationId,
    int? AnalysisRunId,
    int? EvidenceId,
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
    IReadOnlyList<string> EvidenceReferences,
    string? VerifiedByName,
    DateTime? VerifiedAtUtc,
    string? VerificationNote,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record CaseFindingListQuery
{
    /// <summary>0 = Pending, 1 = Confirmed, 2 = FalsePositive. Null returns every status.</summary>
    public int? VerificationStatus { get; init; }

    public int? Severity { get; init; }

    public int? AnalysisRunId { get; init; }

    public string? Search { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

/// <summary>
/// Investigator review decision. VerificationStatus mirrors the enum: 0 reopens to
/// Pending, 1 confirms, 2 marks a false positive. The note is optional reviewer context.
/// </summary>
public sealed record ReviewFindingRequest
{
    public int VerificationStatus { get; init; }

    public string? Note { get; init; }
}
