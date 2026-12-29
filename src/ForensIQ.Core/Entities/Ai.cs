using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>Grounded AI chat conversation scoped to a case. The AI never receives tool access.</summary>
public sealed class AiConversation : Entity
{
    public int CaseId { get; set; }

    public int? InvestigationId { get; set; }

    public int UserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public AiConversationStatus AiConversationStatus { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>One message in a grounded AI conversation, retained with hashes for provenance.</summary>
public sealed class AiMessage : Entity
{
    public int AiConversationId { get; set; }

    public AiMessageRole AiMessageRole { get; set; }

    public int SequenceNumber { get; set; }

    public string Content { get; set; } = string.Empty;

    public string ContentHash { get; set; } = string.Empty;

    public string? EvidenceReferencesJson { get; set; }

    public string? ProviderRequestId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// Durable outbox/idempotency record guaranteeing one logical AI correlation submission per run.
/// </summary>
public sealed class AiOutboxRequest : Entity
{
    public int AnalysisRunId { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public AiOutboxStatus AiOutboxStatus { get; set; }

    public int AttemptCount { get; set; }

    public string ContractVersion { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public string RequestJson { get; set; } = "{}";

    public string? ResponseJson { get; set; }

    public string? ResponseHash { get; set; }

    public string? LeaseOwner { get; set; }

    public DateTime? LeaseExpiresAtUtc { get; set; }

    public DateTime? NextAttemptAtUtc { get; set; }

    public string? LastError { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}
