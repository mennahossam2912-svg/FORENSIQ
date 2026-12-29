using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace ForensIQ.Api.Security;

/// <summary>
/// Generates high-entropy URL-safe secrets and hashes them for storage. Plaintext token values are
/// returned to the caller only once and are never persisted or logged.
/// </summary>
public static class SecureTokens
{
    public static string Create(int byteCount = 64)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(byteCount, 16);
        return WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(byteCount));
    }

    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
    }

    public static bool Equals(string? left, string? right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length &&
               CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    public static string? FindClaim(ClaimsPrincipal? principal, string type) =>
        principal?.FindFirstValue(type);
}
