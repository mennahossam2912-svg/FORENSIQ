using ForensIQ.Core.Enums;

namespace ForensIQ.Core.Entities;

/// <summary>
/// A ForensIQ account. Roles are not stored here: the same person can be a Supervisor in one
/// workspace and an Investigator in another (<see cref="WorkspaceMember"/>).
/// </summary>
public sealed class User : Entity
{
    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    /// <summary>ASP.NET Core Identity PBKDF2 hash. Never a plaintext password.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public bool IsEmailVerified { get; set; }

    public DateTime? EmailVerifiedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;

    public int AccessFailedCount { get; set; }

    public DateTime? LockoutEndUtc { get; set; }

    public DateTime? LastLoginAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Single-use, hashed email-verification or password-reset token.</summary>
public sealed class UserToken : Entity
{
    public int UserId { get; set; }

    public UserTokenPurpose Purpose { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? ConsumedAtUtc { get; set; }

    public string? CreatedByIp { get; set; }

    public string? ConsumedByIp { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// Rotating refresh token. Only a hash is persisted; reuse of a rotated token revokes the family.
/// </summary>
public sealed class RefreshToken : Entity
{
    public int UserId { get; set; }

    public Guid FamilyId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public string? ReplacedByTokenHash { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }

    public string? CreatedByIp { get; set; }

    public string? RevokedByIp { get; set; }

    public string? UserAgent { get; set; }

    public bool IsReuseDetected { get; set; }
}
