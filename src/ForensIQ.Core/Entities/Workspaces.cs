using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>Tenant boundary for cases and memberships. Soft-deleted, never hard-deleted in normal use.</summary>
public sealed class Workspace : Entity
{
    public string Name { get; set; } = string.Empty;

    public WorkspaceType WorkspaceType { get; set; }

    public int OwnerId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Junction between a user and a workspace. Carries the role, which is scoped to this workspace only.
/// </summary>
public sealed class WorkspaceMember : Entity
{
    public int WorkspaceId { get; set; }

    public int UserId { get; set; }

    public WorkspaceRole Role { get; set; }

    public int? InvitedByUserId { get; set; }

    public DateTime JoinedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Single-use, hashed invitation to join a team workspace.</summary>
public sealed class WorkspaceInvitation : Entity
{
    public int WorkspaceId { get; set; }

    public string Email { get; set; } = string.Empty;

    public WorkspaceRole Role { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public int InvitedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? AcceptedAtUtc { get; set; }

    public int? AcceptedByUserId { get; set; }

    public DateTime? RevokedAtUtc { get; set; }
}
