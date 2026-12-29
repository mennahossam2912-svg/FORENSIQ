using System.Text.Json.Serialization;
using ForensIQ.Core.Enums;

namespace ForensIQ.Api.Contracts.Auth;

public sealed record RegisterRequest(string Name, string Email, string Password);

/// <summary>
/// Registration always answers with the same envelope. <see cref="VerificationToken"/> is populated
/// only in Development/Testing so the prototype can be exercised without a real mailbox.
/// </summary>
public sealed record RegisterResponse(string Message, string? VerificationToken);

public sealed record LoginRequest(string Email, string Password, bool RememberMe = false);

public sealed record AccessTokenResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string TokenType,
    string CsrfToken,
    AuthenticatedUserResponse User);

public sealed record AuthenticatedUserResponse(int Id, string Name, string Email, bool IsEmailVerified);

public sealed record MessageResponse(string Message);

public sealed record VerifyEmailRequest(string Token);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ForgotPasswordResponse(string Message, string? ResetToken);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record WorkspaceRoleRequest(WorkspaceRole Role);

public sealed record WorkspaceRoleResponse(WorkspaceRole Role);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AuthTokenType
{
    Bearer,
}
