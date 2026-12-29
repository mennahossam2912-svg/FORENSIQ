using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Http;

namespace ForensIQ.Api.Security;

/// <summary>Identity of the authenticated caller, derived only from the validated JWT.</summary>
public interface ICurrentUser
{
    int? UserId { get; }

    string? Email { get; }

    string? Name { get; }

    bool IsAuthenticated { get; }
}

public sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? UserId
    {
        get
        {
            var value = SecureTokens.FindClaim(_httpContextAccessor.HttpContext?.User, JwtRegisteredClaimNames.Sub);
            return int.TryParse(value, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var id)
                ? id
                : null;
        }
    }

    public string? Email =>
        SecureTokens.FindClaim(_httpContextAccessor.HttpContext?.User, JwtRegisteredClaimNames.Email);

    public string? Name =>
        SecureTokens.FindClaim(_httpContextAccessor.HttpContext?.User, JwtRegisteredClaimNames.Name);

    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;
}
