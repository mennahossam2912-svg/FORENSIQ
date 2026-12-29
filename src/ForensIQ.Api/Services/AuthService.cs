using ForensIQ.Api.Security;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Security;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ForensIQ.Api.Services;

public sealed record RegisterOutcome(string Message, string? VerificationToken);

public sealed record LoginOutcome(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    User User,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    string CsrfToken,
    bool RememberMe);

public sealed record RefreshOutcome(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    User User,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    string CsrfToken);

public sealed record ForgotPasswordOutcome(string Message, string? ResetToken);

/// <summary>
/// Registration, sign-in, refresh rotation, logout and password/verification token flows. All
/// timestamps use the injected clock; secrets are hashed before persistence and never logged.
/// </summary>
public sealed partial class AuthService
{
    private const string GenericLoginFailure =
        "The email or password is incorrect, the account is not verified, or it is disabled.";

    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly AccessTokenIssuer _tokenIssuer;
    private readonly AuditService _audit;
    private readonly IEmailSender _emailSender;
    private readonly IClock _clock;
    private readonly JwtOptions _jwtOptions;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<AuthService> _logger;

    private string? _dummyPasswordHash;

    public AuthService(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        AccessTokenIssuer tokenIssuer,
        AuditService audit,
        IEmailSender emailSender,
        IClock clock,
        IOptions<JwtOptions> jwtOptions,
        IHostEnvironment environment,
        ILogger<AuthService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenIssuer = tokenIssuer;
        _audit = audit;
        _emailSender = emailSender;
        _clock = clock;
        _jwtOptions = jwtOptions.Value;
        _environment = environment;
        _logger = logger;
    }

    private bool ExposeTokens => _environment.IsDevelopment() || _environment.IsEnvironment("Testing");

    public async Task<ServiceResult<RegisterOutcome>> RegisterAsync(
        string name,
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(email);
        var now = _clock.UtcNow.UtcDateTime;
        var genericMessage =
            "If the details are valid, registration was accepted. Check email to verify the account before signing in.";

        if (await _db.Users.AnyAsync(user => user.Email == normalizedEmail, cancellationToken).ConfigureAwait(false))
        {
            return ServiceResult<RegisterOutcome>.Ok(new RegisterOutcome(genericMessage, null));
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                _db.ChangeTracker.Clear();

                await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

                var user = new User
                {
                    Name = name.Trim(),
                    Email = normalizedEmail,
                    IsEmailVerified = false,
                    IsActive = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                };
                user.PasswordHash = _passwordHasher.HashPassword(user, password);
                _db.Users.Add(user);
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                var workspace = new Workspace
                {
                    Name = user.Name,
                    WorkspaceType = WorkspaceType.Personal,
                    OwnerId = user.Id,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                };
                _db.Workspaces.Add(workspace);
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                _db.WorkspaceMembers.Add(new WorkspaceMember
                {
                    WorkspaceId = workspace.Id,
                    UserId = user.Id,
                    Role = WorkspaceRole.Supervisor,
                    JoinedAtUtc = now,
                    IsActive = true,
                });

                var token = SecureTokens.Create();
                _db.UserTokens.Add(new UserToken
                {
                    UserId = user.Id,
                    Purpose = UserTokenPurpose.EmailVerification,
                    TokenHash = SecureTokens.Hash(token),
                    ExpiresAtUtc = now.Add(AuthenticationRules.EmailVerificationTokenLifetime),
                    CreatedAtUtc = now,
                });

                _audit.Record(
                    AuditAction.UserRegistered,
                    workspace.Id,
                    user.Id,
                    "User",
                    user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                await SendEmailSafelyAsync(
                    new EmailMessage(
                        user.Email,
                        user.Name,
                        "Verify your ForensIQ account",
                        $"Use this single-use code to verify your ForensIQ account:{Environment.NewLine}{Environment.NewLine}" +
                        $"{token}{Environment.NewLine}{Environment.NewLine}" +
                        "The code expires in 24 hours. If you did not register, ignore this message."),
                    cancellationToken).ConfigureAwait(false);

                return ServiceResult<RegisterOutcome>.Ok(
                    new RegisterOutcome(genericMessage, ExposeTokens ? token : null));
            }).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // The unique email index won the race. Do not reveal whether the address existed.
            return ServiceResult<RegisterOutcome>.Ok(new RegisterOutcome(genericMessage, null));
        }
    }

    public async Task<ServiceResult<LoginOutcome>> LoginAsync(
        string email,
        string password,
        bool rememberMe,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(email);
        var now = _clock.UtcNow.UtcDateTime;
        var user = await _db.Users
            .FirstOrDefaultAsync(candidate => candidate.Email == normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            // Perform a real verification against a dummy hash so unknown accounts do not return
            // noticeably faster than wrong passwords for existing accounts.
            _ = _passwordHasher.VerifyHashedPassword(new User(), GetDummyHash(), password);
            return InvalidCredentials();
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        var passwordValid = verification is PasswordVerificationResult.Success
            or PasswordVerificationResult.SuccessRehashNeeded;

        if (!passwordValid)
        {
            user.AccessFailedCount++;
            user.UpdatedAtUtc = now;

            if (user.AccessFailedCount >= AuthenticationRules.MaxFailedAccessAttempts)
            {
                user.LockoutEndUtc = now.Add(AuthenticationRules.LockoutDuration);
            }

            _audit.Record(
                AuditAction.AccessDenied,
                null,
                user.Id,
                "User",
                user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new { reason = "invalid-credentials" });

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return InvalidCredentials();
        }

        if (user.LockoutEndUtc is { } lockoutEnd && lockoutEnd > now)
        {
            return ServiceResult<LoginOutcome>.Fail(
                StatusCodes.Status423Locked,
                "Account temporarily locked.",
                "Too many failed sign-in attempts. Try again later.");
        }

        if (!user.IsActive || !user.IsEmailVerified)
        {
            _audit.Record(
                AuditAction.AccessDenied,
                null,
                user.Id,
                "User",
                user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new { reason = user.IsActive ? "email-not-verified" : "account-disabled" });

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return InvalidCredentials();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
        }

        user.AccessFailedCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginAtUtc = now;
        user.UpdatedAtUtc = now;

        var refreshToken = CreateRefreshToken(user.Id, Guid.NewGuid(), now, ipAddress, userAgent, rememberMe);
        _db.RefreshTokens.Add(refreshToken.Entity);

        _audit.Record(
            AuditAction.UserLoggedIn,
            null,
            user.Id,
            "User",
            user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return CreateLoginOutcome(user, refreshToken, rememberMe, now);
    }

    public async Task<ServiceResult<RefreshOutcome>> RefreshAsync(
        string? presentedToken,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(presentedToken))
        {
            return InvalidRefresh();
        }

        var now = _clock.UtcNow.UtcDateTime;
        var tokenHash = SecureTokens.Hash(presentedToken);
        var stored = await _db.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (stored is null)
        {
            return InvalidRefresh();
        }

        if (stored.RevokedAtUtc is not null || stored.ReplacedByTokenHash is not null)
        {
            await RevokeFamilyAsync(stored.FamilyId, ipAddress, now, cancellationToken).ConfigureAwait(false);
            _audit.Record(
                AuditAction.AccessDenied,
                null,
                stored.UserId,
                "RefreshToken",
                stored.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new { reason = "refresh-token-reuse" });
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return InvalidRefresh();
        }

        if (stored.ExpiresAtUtc <= now)
        {
            await _db.RefreshTokens
                .Where(token => token.Id == stored.Id && token.RevokedAtUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(token => token.RevokedAtUtc, now)
                        .SetProperty(token => token.RevokedByIp, NormalizeIp(ipAddress)),
                    cancellationToken)
                .ConfigureAwait(false);

            return InvalidRefresh();
        }

        var user = await _db.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == stored.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null || !user.IsActive || !user.IsEmailVerified)
        {
            await RevokeFamilyAsync(stored.FamilyId, ipAddress, now, cancellationToken).ConfigureAwait(false);
            return InvalidRefresh();
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var plaintext = SecureTokens.Create();
            var replacementHash = SecureTokens.Hash(plaintext);

            var rotated = await _db.RefreshTokens
                .Where(token =>
                    token.Id == stored.Id &&
                    token.RevokedAtUtc == null &&
                    token.ReplacedByTokenHash == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(token => token.RevokedAtUtc, now)
                        .SetProperty(token => token.RevokedByIp, NormalizeIp(ipAddress))
                        .SetProperty(token => token.ReplacedByTokenHash, replacementHash),
                    cancellationToken)
                .ConfigureAwait(false);

            if (rotated == 0)
            {
                await RevokeFamilyAsync(stored.FamilyId, ipAddress, now, cancellationToken).ConfigureAwait(false);
                _audit.Record(
                    AuditAction.AccessDenied,
                    null,
                    stored.UserId,
                    "RefreshToken",
                    stored.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    new { reason = "refresh-token-reuse" });
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return InvalidRefresh();
            }

            // The replacement inherits the family's absolute expiry. Rotation must not extend a
            // 1-day "no remember me" session to the full configured refresh lifetime.
            var refreshExpiresAt = stored.ExpiresAtUtc;
            _db.RefreshTokens.Add(new RefreshToken
            {
                UserId = stored.UserId,
                FamilyId = stored.FamilyId,
                TokenHash = replacementHash,
                ExpiresAtUtc = refreshExpiresAt,
                CreatedAtUtc = now,
                CreatedByIp = NormalizeIp(ipAddress),
                UserAgent = NormalizeUserAgent(userAgent),
            });

            _audit.Record(
                AuditAction.TokenRefreshed,
                null,
                stored.UserId,
                "RefreshToken",
                stored.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            var accessToken = _tokenIssuer.Create(user, now);
            var csrfToken = SecureTokens.Create(32);

            return ServiceResult<RefreshOutcome>.Ok(new RefreshOutcome(
                accessToken.Token,
                accessToken.ExpiresAtUtc,
                user,
                plaintext,
                refreshExpiresAt,
                csrfToken));
        }).ConfigureAwait(false);
    }

    public async Task<ServiceResult<bool>> LogoutAsync(
        int? userId,
        string? presentedToken,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;

        if (!string.IsNullOrWhiteSpace(presentedToken))
        {
            var tokenHash = SecureTokens.Hash(presentedToken);
            var stored = await _db.RefreshTokens
                .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken)
                .ConfigureAwait(false);

            // Logout is allowed with an expired access token: the refresh cookie identifies the
            // session. A caller may never revoke another user's token by presenting its value.
            if (stored is not null &&
                (userId is null || stored.UserId == userId) &&
                stored.RevokedAtUtc is null)
            {
                stored.RevokedAtUtc = now;
                stored.RevokedByIp = NormalizeIp(ipAddress);

                _audit.Record(
                    AuditAction.UserLoggedOut,
                    null,
                    stored.UserId,
                    "RefreshToken",
                    stored.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> VerifyEmailAsync(
        string token,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;
        var tokenHash = SecureTokens.Hash(token);

        var stored = await _db.UserTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate =>
                candidate.TokenHash == tokenHash &&
                candidate.Purpose == UserTokenPurpose.EmailVerification,
                cancellationToken)
            .ConfigureAwait(false);

        if (stored is null || stored.ConsumedAtUtc is not null || stored.ExpiresAtUtc <= now)
        {
            return InvalidToken();
        }

        var user = await _db.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == stored.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null || !user.IsActive)
        {
            return InvalidToken();
        }

        var consumed = await _db.UserTokens
            .Where(candidate => candidate.Id == stored.Id && candidate.ConsumedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.ConsumedAtUtc, now)
                    .SetProperty(candidate => candidate.ConsumedByIp, NormalizeIp(ipAddress)),
                cancellationToken)
            .ConfigureAwait(false);

        if (consumed == 0)
        {
            return InvalidToken();
        }

        if (!user.IsEmailVerified)
        {
            user.IsEmailVerified = true;
            user.EmailVerifiedAtUtc = now;
            user.UpdatedAtUtc = now;
        }

        _audit.Record(
            AuditAction.UserEmailVerified,
            null,
            user.Id,
            "User",
            user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<ForgotPasswordOutcome>> ForgotPasswordAsync(
        string email,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(email);
        var now = _clock.UtcNow.UtcDateTime;
        var genericMessage =
            "If an active account exists for that address, a password-reset message has been sent.";

        var user = await _db.Users
            .FirstOrDefaultAsync(candidate => candidate.Email == normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        if (user is null || !user.IsActive)
        {
            return ServiceResult<ForgotPasswordOutcome>.Ok(new ForgotPasswordOutcome(genericMessage, null));
        }

        var token = SecureTokens.Create();
        _db.UserTokens.Add(new UserToken
        {
            UserId = user.Id,
            Purpose = UserTokenPurpose.PasswordReset,
            TokenHash = SecureTokens.Hash(token),
            ExpiresAtUtc = now.Add(AuthenticationRules.PasswordResetTokenLifetime),
            CreatedAtUtc = now,
        });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await SendEmailSafelyAsync(
            new EmailMessage(
                user.Email,
                user.Name,
                "Reset your ForensIQ password",
                $"Use this single-use code to reset your ForensIQ password:{Environment.NewLine}{Environment.NewLine}" +
                $"{token}{Environment.NewLine}{Environment.NewLine}" +
                "The code expires in one hour. If you did not request a reset, ignore this message."),
            cancellationToken).ConfigureAwait(false);

        return ServiceResult<ForgotPasswordOutcome>.Ok(
            new ForgotPasswordOutcome(genericMessage, ExposeTokens ? token : null));
    }

    public async Task<ServiceResult<bool>> ResetPasswordAsync(
        string token,
        string newPassword,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;
        var tokenHash = SecureTokens.Hash(token);

        var stored = await _db.UserTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate =>
                candidate.TokenHash == tokenHash &&
                candidate.Purpose == UserTokenPurpose.PasswordReset,
                cancellationToken)
            .ConfigureAwait(false);

        if (stored is null || stored.ConsumedAtUtc is not null || stored.ExpiresAtUtc <= now)
        {
            return InvalidToken();
        }

        var user = await _db.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == stored.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null || !user.IsActive)
        {
            return InvalidToken();
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var consumed = await _db.UserTokens
                .Where(candidate => candidate.Id == stored.Id && candidate.ConsumedAtUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(candidate => candidate.ConsumedAtUtc, now)
                        .SetProperty(candidate => candidate.ConsumedByIp, NormalizeIp(ipAddress)),
                    cancellationToken)
                .ConfigureAwait(false);

            if (consumed == 0)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return InvalidToken();
            }

            var currentUser = await _db.Users
                .FirstAsync(candidate => candidate.Id == stored.UserId, cancellationToken)
                .ConfigureAwait(false);

            currentUser.PasswordHash = _passwordHasher.HashPassword(currentUser, newPassword);
            currentUser.AccessFailedCount = 0;
            currentUser.LockoutEndUtc = null;
            currentUser.UpdatedAtUtc = now;

            await _db.RefreshTokens
                .Where(candidate => candidate.UserId == currentUser.Id && candidate.RevokedAtUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(candidate => candidate.RevokedAtUtc, now)
                        .SetProperty(candidate => candidate.RevokedByIp, NormalizeIp(ipAddress)),
                    cancellationToken)
                .ConfigureAwait(false);

            _audit.Record(
                AuditAction.UserPasswordReset,
                null,
                currentUser.Id,
                "User",
                currentUser.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return ServiceResult<bool>.Ok(true);
        }).ConfigureAwait(false);
    }

    private ServiceResult<LoginOutcome> CreateLoginOutcome(
        User user,
        (RefreshToken Entity, string Plaintext, DateTime ExpiresAtUtc) refresh,
        bool rememberMe,
        DateTime now)
    {
        var accessToken = _tokenIssuer.Create(user, now);
        var csrfToken = SecureTokens.Create(32);

        return ServiceResult<LoginOutcome>.Ok(new LoginOutcome(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            user,
            refresh.Plaintext,
            refresh.ExpiresAtUtc,
            csrfToken,
            rememberMe));
    }

    private (RefreshToken Entity, string Plaintext, DateTime ExpiresAtUtc) CreateRefreshToken(
        int userId,
        Guid familyId,
        DateTime now,
        string? ipAddress,
        string? userAgent,
        bool rememberMe)
    {
        var plaintext = SecureTokens.Create();
        var expiresAt = now.AddDays(rememberMe ? _jwtOptions.RefreshTokenDays : 1);

        var entity = new RefreshToken
        {
            UserId = userId,
            FamilyId = familyId,
            TokenHash = SecureTokens.Hash(plaintext),
            ExpiresAtUtc = expiresAt,
            CreatedAtUtc = now,
            CreatedByIp = NormalizeIp(ipAddress),
            UserAgent = NormalizeUserAgent(userAgent),
        };

        return (entity, plaintext, expiresAt);
    }

    private async Task RevokeFamilyAsync(
        Guid familyId,
        string? ipAddress,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await _db.RefreshTokens
            .Where(token => token.FamilyId == familyId && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.RevokedAtUtc, now)
                    .SetProperty(token => token.RevokedByIp, NormalizeIp(ipAddress))
                    .SetProperty(token => token.IsReuseDetected, true),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task SendEmailSafelyAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await _emailSender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // Never log the message body or the token it carries.
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                LogEmailDeliveryFailed(_logger, exception.GetType().Name);
            }
        }
    }

    [LoggerMessage(
        EventId = 1202,
        Level = LogLevel.Warning,
        Message = "Transactional email could not be written to the development drop folder ({ExceptionType}).")]
    private static partial void LogEmailDeliveryFailed(ILogger logger, string exceptionType);

    private string GetDummyHash()
    {
        return _dummyPasswordHash ??= _passwordHasher.HashPassword(
            new User { Name = "dummy", Email = "dummy@invalid.local" },
            "ForensIQ!DummyPassword2026");
    }

    private static ServiceResult<LoginOutcome> InvalidCredentials() =>
        ServiceResult<LoginOutcome>.Fail(StatusCodes.Status401Unauthorized, "Invalid credentials.", GenericLoginFailure);

    private static ServiceResult<RefreshOutcome> InvalidRefresh() =>
        ServiceResult<RefreshOutcome>.Fail(
            StatusCodes.Status401Unauthorized,
            "Invalid session.",
            "The refresh session is missing, expired, revoked or reused. Sign in again.");

    private static ServiceResult<bool> InvalidToken() =>
        ServiceResult<bool>.Fail(
            StatusCodes.Status400BadRequest,
            "Invalid or expired token.",
            "The token is invalid, already used or expired. Request a new one.");

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string? NormalizeIp(string? ipAddress) =>
        string.IsNullOrWhiteSpace(ipAddress)
            ? null
            : ipAddress.Length <= 45 ? ipAddress : ipAddress[..45];

    private static string? NormalizeUserAgent(string? userAgent) =>
        string.IsNullOrWhiteSpace(userAgent)
            ? null
            : userAgent.Length <= 512 ? userAgent : userAgent[..512];
}
