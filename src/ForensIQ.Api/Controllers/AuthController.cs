using ForensIQ.Api.Contracts.Auth;
using ForensIQ.Api.DependencyInjection;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Anonymous authentication endpoints. Every anonymous action is listed here explicitly; the
/// fallback policy still protects every other controller. Refresh and logout use the HttpOnly
/// refresh cookie plus a double-submit CSRF header.
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(ApiServiceCollectionExtensions.AuthRateLimitPolicy)]
[Route("api/v1/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly AuthService _auth;
    private readonly AuthCookieWriter _cookies;

    public AuthController(AuthService auth, AuthCookieWriter cookies)
    {
        _auth = auth;
        _cookies = cookies;
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth
            .RegisterAsync(request.Name, request.Email, request.Password, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return ProblemFrom(result.Error!);
        }

        return Accepted(new RegisterResponse(result.Value!.Message, result.Value.VerificationToken));
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status423Locked)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth
            .LoginAsync(
                request.Email,
                request.Password,
                request.RememberMe,
                ClientIp,
                UserAgent,
                cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return ProblemFrom(result.Error!);
        }

        var value = result.Value!;
        _cookies.Write(
            Response,
            value.RefreshToken,
            value.RefreshTokenExpiresAtUtc,
            value.CsrfToken,
            value.RememberMe);

        return Ok(ToResponse(value.AccessToken, value.AccessTokenExpiresAtUtc, value.CsrfToken, value.User));
    }

    [HttpPost("refresh")]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (!_cookies.IsCsrfRequestValid(Request))
        {
            return CsrfProblem();
        }

        var result = await _auth
            .RefreshAsync(
                Request.Cookies[AuthCookieWriter.RefreshCookieName],
                ClientIp,
                UserAgent,
                cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            _cookies.Clear(Response);
            return ProblemFrom(result.Error!);
        }

        var value = result.Value!;
        _cookies.Write(
            Response,
            value.RefreshToken,
            value.RefreshTokenExpiresAtUtc,
            value.CsrfToken,
            rememberMe: true);

        return Ok(ToResponse(value.AccessToken, value.AccessTokenExpiresAtUtc, value.CsrfToken, value.User));
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var presented = Request.Cookies[AuthCookieWriter.RefreshCookieName];

        if (!string.IsNullOrWhiteSpace(presented) && !_cookies.IsCsrfRequestValid(Request))
        {
            return CsrfProblem();
        }

        await _auth
            .LogoutAsync(null, presented, ClientIp, cancellationToken)
            .ConfigureAwait(false);

        _cookies.Clear(Response);
        return NoContent();
    }

    [HttpPost("verify-email")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail(
        [FromBody] VerifyEmailRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth
            .VerifyEmailAsync(request.Token, ClientIp, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded
            ? Ok(new MessageResponse("Email verified. You can sign in now."))
            : ProblemFrom(result.Error!);
    }

    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(ForgotPasswordResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth
            .ForgotPasswordAsync(request.Email, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return ProblemFrom(result.Error!);
        }

        return Ok(new ForgotPasswordResponse(result.Value!.Message, result.Value.ResetToken));
    }

    [HttpPost("reset-password")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth
            .ResetPasswordAsync(request.Token, request.NewPassword, ClientIp, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded
            ? Ok(new MessageResponse("Password reset. Sign in with the new password."))
            : ProblemFrom(result.Error!);
    }

    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? UserAgent => Request.Headers.UserAgent.ToString();

    private static AccessTokenResponse ToResponse(
        string accessToken,
        DateTime expiresAtUtc,
        string csrfToken,
        User user) =>
        new(
            accessToken,
            expiresAtUtc,
            "Bearer",
            csrfToken,
            new AuthenticatedUserResponse(user.Id, user.Name, user.Email, user.IsEmailVerified));
}
