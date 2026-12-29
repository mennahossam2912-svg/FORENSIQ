namespace ForensIQ.Core.Security;

/// <summary>
/// Authentication policy constants shared by the API and its tests. Keeping them in Core prevents
/// the password, lockout and token lifetime rules from drifting between layers.
/// </summary>
public static class AuthenticationRules
{
    public const int PasswordMinLength = 12;
    public const int PasswordMaxLength = 128;

    /// <summary>PBKDF2 iteration count for the ASP.NET Core Identity password hasher.</summary>
    public const int PasswordHashIterations = 600_000;

    public const int MaxFailedAccessAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan EmailVerificationTokenLifetime = TimeSpan.FromHours(24);
    public static readonly TimeSpan PasswordResetTokenLifetime = TimeSpan.FromHours(1);
    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    /// <summary>
    /// Requires at least three of four character classes (lower, upper, digit, symbol) and a
    /// length of 12–128 characters. Spaces are allowed because passphrases are encouraged.
    /// </summary>
    public static bool IsPasswordAcceptable(string? password)
    {
        if (password is null ||
            password.Length < PasswordMinLength ||
            password.Length > PasswordMaxLength)
        {
            return false;
        }

        var hasLower = false;
        var hasUpper = false;
        var hasDigit = false;
        var hasSymbol = false;

        foreach (var character in password)
        {
            if (char.IsLower(character))
            {
                hasLower = true;
            }
            else if (char.IsUpper(character))
            {
                hasUpper = true;
            }
            else if (char.IsDigit(character))
            {
                hasDigit = true;
            }
            else if (!char.IsWhiteSpace(character))
            {
                hasSymbol = true;
            }
        }

        var classes = (hasLower ? 1 : 0) + (hasUpper ? 1 : 0) + (hasDigit ? 1 : 0) + (hasSymbol ? 1 : 0);
        return classes >= 3;
    }
}
