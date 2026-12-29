using System.ComponentModel.DataAnnotations;

namespace ForensIQ.Core.Configuration;

/// <summary>
/// JWT issuing/validation settings. The signing key is supplied through environment variables or
/// user secrets and is never committed to the repository.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    [MaxLength(200)]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Audience { get; set; } = string.Empty;

    [Required]
    [MinLength(32)]
    [MaxLength(512)]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 120)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 60)]
    public int RefreshTokenDays { get; set; } = 7;

    [Range(0, 300)]
    public int ClockSkewSeconds { get; set; } = 30;
}
