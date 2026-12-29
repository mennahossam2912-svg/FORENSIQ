using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>Investigation attached one-to-one to a case.</summary>
public sealed class Investigation : Entity
{
    public int CaseId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Summary { get; set; }

    public InvestigationStatus InvestigationStatus { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public DateTime? ClosedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

/// <summary>Free-text investigator note. Author and timestamps are always server-set.</summary>
public sealed class InvestigationNote : Entity
{
    public int InvestigationId { get; set; }

    public int AuthorUserId { get; set; }

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
