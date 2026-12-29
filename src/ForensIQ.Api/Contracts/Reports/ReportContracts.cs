namespace ForensIQ.Api.Contracts.Reports;

public sealed record GenerateReportRequest
{
    /// <summary>0 = Technical, 1 = Executive. Mirrors the ReportType enum.</summary>
    public int ReportType { get; init; }

    public string? Title { get; init; }
}

public sealed record ReportListItem(
    int ReportId,
    int InvestigationId,
    string Title,
    int ReportType,
    int Status,
    int LatestVersionNumber,
    DateTime GeneratedAtUtc,
    string GeneratedByName);

public sealed record ReportVersionItem(
    int VersionId,
    int VersionNumber,
    int Status,
    string Sha256,
    long SizeBytes,
    DateTime GeneratedAtUtc,
    string GeneratedByName);

// ---- Snapshot payload (serialized into ReportVersion.SnapshotJson) ----

public sealed record ReportEvidenceItem(
    int Id,
    string FileName,
    int EvidenceType,
    int EvidenceStatus,
    long SizeBytes,
    string? IntegrityHash,
    string? UploadedByName,
    DateTime UploadedAtUtc);

public sealed record ReportRunItem(
    int Id,
    int EvidenceId,
    string EvidenceFileName,
    int Status,
    int AttemptNumber,
    int? DeterministicScore,
    int? AiBlendedScore,
    string VolatilityToolName,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc);

public sealed record ReportFindingItem(
    int Id,
    int? AnalysisRunId,
    string Title,
    string Description,
    string Category,
    int Severity,
    int RiskScore,
    int VerificationStatus,
    string? AttackTechniqueId,
    string? AttackTactic,
    string? VerifiedByName,
    DateTime? VerifiedAtUtc,
    string? VerificationNote,
    IReadOnlyList<string> EvidenceReferences);

public sealed record ReportEventItem(
    long Id,
    DateTime OccurredAtUtc,
    string Title,
    string Description,
    bool IsSuspicious,
    string? AttackTechniqueId);

public sealed record ReportArtifactItem(
    string StableId,
    int ArtifactType,
    string Name,
    bool IsSuspicious,
    IReadOnlyList<string> Indicators,
    DateTime? OccurredAtUtc);

public sealed record ReportNoteItem(
    int Id,
    string AuthorName,
    string Content,
    DateTime CreatedAtUtc);

public sealed record ReportSnapshot(
    string SchemaVersion,
    string CaseNumber,
    string CaseTitle,
    string? CaseDescription,
    int CaseStatus,
    string GeneratedAtUtc,
    string GeneratedByName,
    IReadOnlyList<ReportEvidenceItem> Evidence,
    IReadOnlyList<ReportRunItem> Runs,
    IReadOnlyList<ReportFindingItem> Findings,
    IReadOnlyList<ReportEventItem> TimelineEvents,
    IReadOnlyList<ReportArtifactItem> SuspiciousArtifacts,
    IReadOnlyList<ReportNoteItem> Notes);

public sealed record ReportDetailResponse(
    int ReportId,
    int InvestigationId,
    string Title,
    int ReportType,
    int Status,
    int LatestVersionNumber,
    DateTime GeneratedAtUtc,
    string GeneratedByName,
    IReadOnlyList<ReportVersionItem> Versions,
    ReportSnapshot Snapshot);
