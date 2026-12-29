using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>Investigation case. Case number is unique inside its workspace.</summary>
public sealed class Case : Entity
{
    public int WorkspaceId { get; set; }

    public string CaseNumber { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Optional external reference, unique inside a workspace when present.</summary>
    public string? ReferenceNumber { get; set; }

    /// <summary>
    /// JSON array of up to 10 short tags (each at most 30 characters). The database enforces valid
    /// JSON with a CHECK constraint; cardinality and length are enforced by API validation.
    /// </summary>
    public string? Tags { get; set; }

    public CaseStatus CaseStatus { get; set; }

    public CasePriority Priority { get; set; } = CasePriority.Medium;

    public int CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime? ClosedAtUtc { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

/// <summary>
/// Junction assigning an Investigator to a Case. A case/investigator pair is unique and auditable.
/// </summary>
public sealed class CaseAssignment : Entity
{
    public int CaseId { get; set; }

    public int InvestigatorId { get; set; }

    public int AssignedByUserId { get; set; }

    public DateTime AssignedAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }

    public string? Notes { get; set; }
}
