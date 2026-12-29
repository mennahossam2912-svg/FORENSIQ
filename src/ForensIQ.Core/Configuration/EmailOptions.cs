using System.ComponentModel.DataAnnotations;

namespace ForensIQ.Core.Configuration;

/// <summary>
/// Development email settings. The prototype has no real provider; messages are written to a local
/// drop folder outside the web root and outside application logs.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Absolute or content-root-relative drop folder. Empty means App_Data/mail.</summary>
    [MaxLength(500)]
    public string DropPath { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(320)]
    public string FromAddress { get; set; } = "no-reply@forensiq.local";

    [Required]
    [MaxLength(200)]
    public string FromName { get; set; } = "ForensIQ";
}
