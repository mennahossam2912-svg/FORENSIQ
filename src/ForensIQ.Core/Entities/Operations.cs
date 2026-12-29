using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>
/// Append-only security audit entry. A database trigger rejects UPDATE and DELETE. Never contains
/// secrets, tokens, passwords, or evidence content.
/// </summary>
public sealed class AuditLog : LongEntity
{
    public int? WorkspaceId { get; set; }

    public int? UserId { get; set; }

    public AuditAction AuditAction { get; set; }

    public string EntityType { get; set; } = string.Empty;

    public string? EntityId { get; set; }

    public string? CorrelationId { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    public string? DetailsJson { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Persisted, user-scoped in-app notification with read/unread state.</summary>
public sealed class Notification : Entity
{
    public int UserId { get; set; }

    public int? WorkspaceId { get; set; }

    public NotificationType Type { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    /// <summary>Entity type the notification links to (Case, Evidence, Report, ...), never a raw URL.</summary>
    public string? TargetType { get; set; }

    /// <summary>Entity identifier the notification links to; the UI resolves the authorized route.</summary>
    public string? TargetId { get; set; }

    public bool IsRead { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? ReadAtUtc { get; set; }
}

/// <summary>
/// Durable background-job record with lease, retry, and dead-letter state. Survives process restarts.
/// </summary>
public sealed class JobRecord : Entity
{
    public int? WorkspaceId { get; set; }

    public JobType JobType { get; set; }

    public JobStatus JobStatus { get; set; }

    public int Priority { get; set; }

    public string? DeduplicationKey { get; set; }

    public string PayloadJson { get; set; } = "{}";

    public int AttemptCount { get; set; }

    public int MaxAttempts { get; set; }

    public string? LeaseOwner { get; set; }

    public DateTime? LeaseExpiresAtUtc { get; set; }

    public DateTime ScheduledAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string? LastError { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
