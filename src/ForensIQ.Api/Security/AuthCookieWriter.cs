using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace ForensIQ.Api.Security;

/// <summary>
/// Writes and clears the refresh and CSRF cookies. The refresh token is HttpOnly and SameSite=Strict;
/// the CSRF token is readable by the single-page client so it can echo it in the
/// <see cref="CsrfHeaderName"/> header (double-submit defence). Both cookies are Secure outside
/// Development/Testing so local HTTP development remains usable without weakening production.
/// </summary>
public sealed class AuthCookieWriter
{
    public const string RefreshCookieName = "forensiq_refresh";
    public const string CsrfCookieName = "forensiq_csrf";
    public const string CsrfHeaderName = "X-CSRF-Token";

    private const string CookiePath = "/api/v1/auth";

    private readonly IHostEnvironment _environment;

    public AuthCookieWriter(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        _environment = environment;
    }

    public void Write(
        HttpResponse response,
        string refreshToken,
        DateTime refreshTokenExpiresAtUtc,
        string csrfToken,
        bool rememberMe)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(csrfToken);

        var securePolicy = UseSecureCookies()
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;

        var refreshOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = securePolicy == CookieSecurePolicy.Always,
            SameSite = SameSiteMode.Strict,
            Path = CookiePath,
            IsEssential = true,
            Expires = rememberMe ? new DateTimeOffset(refreshTokenExpiresAtUtc, TimeSpan.Zero) : null,
        };

        response.Cookies.Append(RefreshCookieName, refreshToken, refreshOptions);

        response.Cookies.Append(
            CsrfCookieName,
            csrfToken,
            new CookieOptions
            {
                HttpOnly = false,
                Secure = securePolicy == CookieSecurePolicy.Always,
                SameSite = SameSiteMode.Strict,
                Path = CookiePath,
                IsEssential = true,
                // Expire with the refresh token so a remembered session can still refresh after a
                // browser restart (the double-submit cookie is not a credential on its own).
                Expires = new DateTimeOffset(refreshTokenExpiresAtUtc, TimeSpan.Zero),
            });
    }

    public void Clear(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        var securePolicy = UseSecureCookies()
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;

        var expired = new CookieOptions
        {
            HttpOnly = true,
            Secure = securePolicy == CookieSecurePolicy.Always,
            SameSite = SameSiteMode.Strict,
            Path = CookiePath,
            IsEssential = true,
            Expires = DateTimeOffset.UnixEpoch,
        };

        response.Cookies.Delete(RefreshCookieName, expired);

        response.Cookies.Delete(
            CsrfCookieName,
            new CookieOptions
            {
                HttpOnly = false,
                Secure = securePolicy == CookieSecurePolicy.Always,
                SameSite = SameSiteMode.Strict,
                Path = CookiePath,
                IsEssential = true,
                Expires = DateTimeOffset.UnixEpoch,
            });
    }

    /// <summary>
    /// Double-submit CSRF check: the header must be present and equal to the CSRF cookie in constant
    /// time. SameSite=Strict cookies are an additional layer, never the only one.
    /// </summary>
    public bool IsCsrfRequestValid(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var header = request.Headers[CsrfHeaderName].ToString();
        var cookie = request.Cookies[CsrfCookieName];

        if (string.IsNullOrWhiteSpace(header) || string.IsNullOrWhiteSpace(cookie))
        {
            return false;
        }

        var headerBytes = Encoding.UTF8.GetBytes(header);
        var cookieBytes = Encoding.UTF8.GetBytes(cookie);

        return headerBytes.Length == cookieBytes.Length &&
               CryptographicOperations.FixedTimeEquals(headerBytes, cookieBytes);
    }

    private bool UseSecureCookies() =>
        !_environment.IsDevelopment() && !_environment.IsEnvironment("Testing");
}
