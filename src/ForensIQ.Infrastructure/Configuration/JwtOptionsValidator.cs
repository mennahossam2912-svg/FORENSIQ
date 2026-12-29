using System.Text;
using ForensIQ.Core.Configuration;
using Microsoft.Extensions.Options;

namespace ForensIQ.Infrastructure.Configuration;

public static class JwtOptionsValidation
{
    public static IReadOnlyList<string> Validate(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            errors.Add("Jwt:Issuer is required.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            errors.Add("Jwt:Audience is required.");
        }

        if (string.IsNullOrWhiteSpace(options.SigningKey))
        {
            errors.Add("Jwt:SigningKey is required. Provide it through user secrets or the Jwt__SigningKey environment variable.");
        }
        else if (Encoding.UTF8.GetByteCount(options.SigningKey) < 32)
        {
            errors.Add("Jwt:SigningKey must be at least 32 bytes (256 bits) of entropy.");
        }

        if (options.AccessTokenMinutes is < 1 or > 120)
        {
            errors.Add("Jwt:AccessTokenMinutes must be between 1 and 120.");
        }

        if (options.RefreshTokenDays is < 1 or > 60)
        {
            errors.Add("Jwt:RefreshTokenDays must be between 1 and 60.");
        }

        return errors;
    }
}

public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var errors = JwtOptionsValidation.Validate(options);
        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(errors);
    }
}
