using Microsoft.AspNetCore.Http;

namespace ForensIQ.Api.Contracts.Evidence;

/// <summary>Starts a resumable upload. All sizes and chunk counts are revalidated by the server.</summary>
public sealed record StartUploadRequest(
    string FileName,
    string? Description,
    long SizeBytes,
    int ChunkSizeBytes,
    int TotalChunks,
    int EvidenceType);

/// <summary>One sequential chunk. The multipart field names are <c>index</c> and <c>chunk</c>.</summary>
public sealed record ChunkUploadRequest(int Index, IFormFile? Chunk);

public sealed record CompleteUploadRequest(string? ClientSha256);

/// <summary>
/// Case-scoped evidence page. <c>Search</c> is a trimmed prefix term matched against the display
/// file name and SHA-256 (both indexed for prefix lookup) plus an exact numeric evidence id;
/// <c>EvidenceType</c> is an exact type match. Infix/fuzzy search is not supported.
/// </summary>
public sealed record EvidenceListQuery(
    int? Status,
    bool IncludeDeleted,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    int? EvidenceType = null);

public sealed record EvidenceCustodyQuery(int Page = 1, int PageSize = 20);

public sealed record UploadSessionResponse(
    int Id,
    int EvidenceId,
    int Status,
    int ChunkSizeBytes,
    int TotalChunks,
    long TotalBytes,
    long ReceivedBytes,
    IReadOnlyList<int> ReceivedChunks,
    DateTime ExpiresAtUtc,
    DateTime CreatedAtUtc,
    DateTime LastActivityAtUtc,
    DateTime? CompletedAtUtc,
    string? FailureReason);

public sealed record EvidenceSummaryResponse(
    int Id,
    int CaseId,
    string FileName,
    string? Description,
    int EvidenceType,
    int EvidenceStatus,
    long SizeBytes,
    string? IntegrityHash,
    string HashAlgorithm,
    DateTime UploadedAtUtc,
    DateTime? VerifiedAtUtc,
    int RawDumpDeletionOutcome,
    DateTime? RawDumpDeletedAtUtc,
    string? RawDumpDeletionMethod,
    string? RawDumpDeletionVerification,
    bool RawDumpAvailable,
    int UploadedByUserId,
    string UploadedByName,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record EvidenceDetailResponse(
    EvidenceSummaryResponse Evidence,
    UploadSessionResponse? UploadSession,
    IReadOnlyList<EvidenceCustodyEntryResponse> RecentCustody);

public sealed record UploadStartResponse(
    EvidenceSummaryResponse Evidence,
    UploadSessionResponse Session);

public sealed record UploadCompleteResponse(
    EvidenceSummaryResponse Evidence,
    UploadSessionResponse Session);

public sealed record EvidenceCustodyEntryResponse(
    long Id,
    int CustodyAction,
    int? PerformedByUserId,
    string? PerformedByName,
    string? EvidenceHash,
    string? Details,
    DateTime CreatedAtUtc);

public sealed record EvidenceCustodyPageResponse(
    IReadOnlyList<EvidenceCustodyEntryResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    bool HasNextPage);

public sealed record RawDumpDeletionResponse(
    int EvidenceId,
    int? AnalysisRunId,
    int Outcome,
    string Method,
    string? Verification,
    DateTime? DeletedAtUtc,
    bool Changed);
