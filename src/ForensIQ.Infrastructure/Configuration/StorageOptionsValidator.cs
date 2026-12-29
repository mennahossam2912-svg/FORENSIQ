using System.Text.RegularExpressions;
using ForensIQ.Core.Configuration;
using Microsoft.Extensions.Options;

namespace ForensIQ.Infrastructure.Configuration;

/// <summary>Validates the upload-related storage settings that DataAnnotations cannot express.</summary>
public sealed class StorageOptionsValidator : IValidateOptions<StorageOptions>
{
    private static readonly Regex ExtensionPattern = new(
        @"^\.[A-Za-z0-9]{1,10}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Executable formats must never be accepted as memory evidence.</summary>
    private static readonly HashSet<string> ForbiddenExtensions = new(StringComparer.Ordinal)
    {
        ".bat", ".cmd", ".com", ".cpl", ".dll", ".exe", ".hta", ".jar",
        ".js", ".msi", ".ps1", ".scr", ".sh", ".vbs",
    };

    public ValidateOptionsResult Validate(string? name, StorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();
        var extensions = options.ParseAllowedExtensions();

        if (extensions.Count == 0)
        {
            errors.Add("Storage:AllowedExtensions must contain at least one extension.");
        }

        foreach (var extension in extensions)
        {
            if (!ExtensionPattern.IsMatch(extension))
            {
                errors.Add($"Storage:AllowedExtensions contains an invalid extension '{extension}'.");
            }
            else if (ForbiddenExtensions.Contains(extension))
            {
                errors.Add($"Storage:AllowedExtensions contains a forbidden executable extension '{extension}'.");
            }
        }

        if (options.MaxChunkSizeBytes > options.MaxFileSizeBytes)
        {
            errors.Add("Storage:MaxChunkSizeBytes must not exceed Storage:MaxFileSizeBytes.");
        }

        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(errors);
    }
}
