using System.Text;

namespace ForensIQ.Core.Security;

/// <summary>
/// Shared rules for hostile, client-supplied evidence names. The sanitized name is display-only;
/// the random server-generated storage name is the only value used to build a filesystem path.
/// </summary>
public static class UploadRules
{
    private static readonly string[] MemoryImageExtensions = [".raw", ".vmem", ".dmp", ".mem"];

    /// <summary>
    /// Removes path components and control characters. Returns an empty string when nothing safe
    /// remains. The result is never used for storage IO.
    /// </summary>
    public static string SanitizeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        var withoutPaths = fileName
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault(string.Empty);

        var builder = new StringBuilder(withoutPaths.Length);
        foreach (var character in withoutPaths)
        {
            if (char.IsControl(character) || character is '\u200E' or '\u200F' or '\u202A' or '\u202B' or '\u202C' or '\u202D' or '\u202E')
            {
                continue;
            }

            builder.Append(character);
        }

        var sanitized = builder.ToString().Trim().TrimStart('.');
        return sanitized.Length > 255 ? sanitized[..255] : sanitized;
    }

    /// <summary>True when the sanitized name ends with one of the configured extensions.</summary>
    public static bool HasAllowedExtension(
        string? sanitizedFileName,
        IReadOnlyList<string> allowedExtensions)
    {
        if (string.IsNullOrWhiteSpace(sanitizedFileName))
        {
            return false;
        }

        var extension = Path.GetExtension(sanitizedFileName);
        if (string.IsNullOrWhiteSpace(extension))
        {
            return false;
        }

        return allowedExtensions.Any(allowed =>
            string.Equals(allowed, extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Lower-case extension with its leading dot, taken only from the server random name.</summary>
    public static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        var trimmed = extension.Trim().ToLowerInvariant();
        return trimmed.StartsWith('.') ? trimmed : "." + trimmed;
    }

    /// <summary>
    /// Conservative plausibility rule. There is no universal memory-image magic signature, so this
    /// checks declared/actual size and extension only; it never claims format identification.
    /// </summary>
    public static bool IsPlausibleMemoryImage(string storageName, long byteCount) =>
        byteCount > 0 &&
        HasAllowedExtension(storageName, MemoryImageExtensions);
}
