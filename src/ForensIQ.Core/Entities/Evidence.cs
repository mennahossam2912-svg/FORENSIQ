using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>
/// One evidence item in a case. The raw memory dump lives outside the web root under a random
/// server-side name; only its hash and metadata are retained after the analysis attempt ends.
/// </summary>
public sealed class Evidence : Entity
{
    public int CaseId { get; set; }

    public int UploadedByUserId { get; set; }

    /// <summary>
    /// Client-supplied display name after sanitisation. Never used to build a filesystem path; the
    /// random <see cref="StorageName"/> is the only name used on disk.
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Investigator-provided description; untrusted text, escaped on output.</summary>
    public string? Description { get; set; }

    /// <summary>Unpredictable server-side file name.</summary>
    public string StorageName { get; set; } = string.Empty;

    /// <summary>Relative storage path resolved by <c>IEvidenceStorage</c>.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public string? ContentType { get; set; }

    public EvidenceType EvidenceType { get; set; }

    public EvidenceStatus EvidenceStatus { get; set; }

    public long SizeBytes { get; set; }

    /// <summary>Lower-case hexadecimal SHA-256 computed while streaming the upload.</summary>
    public string IntegrityHash { get; set; } = string.Empty;

    public string HashAlgorithm { get; set; } = "SHA-256";

    public DateTime UploadedAtUtc { get; set; }

    public DateTime? VerifiedAtUtc { get; set; }

    public DateTime? RawDumpDeletedAtUtc { get; set; }

    public DeletionOutcome RawDumpDeletionOutcome { get; set; }

    public string? RawDumpDeletionMethod { get; set; }

    public string? RawDumpDeletionVerification { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Append-only chain-of-custody entry. A database trigger rejects UPDATE and DELETE.
/// </summary>
public sealed class EvidenceCustodyLog : LongEntity
{
    public int EvidenceId { get; set; }

    /// <summary>Navigation used when the evidence key is generated in the same unit of work.</summary>
    public Evidence Evidence { get; set; } = null!;

    public CustodyAction CustodyAction { get; set; }

    /// <summary>Null for system actions such as the raw-dump deletion sweep.</summary>
    public int? PerformedByUserId { get; set; }

    public string? EvidenceHash { get; set; }

    public string? Details { get; set; }

    public string? IpAddress { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Resumable chunked upload state for one evidence item.</summary>
public sealed class UploadSession : Entity
{
    public int EvidenceId { get; set; }

    /// <summary>Navigation used so the evidence and its first session share one generated key.</summary>
    public Evidence Evidence { get; set; } = null!;

    public int CreatedByUserId { get; set; }

    public UploadSessionStatus UploadSessionStatus { get; set; }

    public int ChunkSizeBytes { get; set; }

    public int TotalChunks { get; set; }

    public long TotalBytes { get; set; }

    public long ReceivedBytes { get; set; }

    /// <summary>JSON array of received chunk indexes. Server-authored, never client-trusted.</summary>
    public string ReceivedChunksJson { get; set; } = "[]";

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime LastActivityAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string? FailureReason { get; set; }
}
