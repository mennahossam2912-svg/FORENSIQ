using ForensIQ.Api.Contracts.Users;
using ForensIQ.Core.Abstractions;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>Profile reads and updates. Authorization is the authenticated user's own id only.</summary>
public sealed class UserService
{
    private readonly AppDbContext _db;
    private readonly IClock _clock;

    public UserService(AppDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<ServiceResult<UserProfileResponse>> GetProfileAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var profile = await _db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new UserProfileResponse(
                user.Id,
                user.Name,
                user.Email,
                user.IsEmailVerified,
                user.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return profile is null
            ? ServiceResult<UserProfileResponse>.Fail(
                StatusCodes.Status404NotFound,
                "User not found.",
                "The account no longer exists.")
            : ServiceResult<UserProfileResponse>.Ok(profile);
    }

    public async Task<ServiceResult<UserProfileResponse>> UpdateProfileAsync(
        int userId,
        string name,
        CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return ServiceResult<UserProfileResponse>.Fail(
                StatusCodes.Status404NotFound,
                "User not found.",
                "The account no longer exists.");
        }

        user.Name = name.Trim();
        user.UpdatedAtUtc = _clock.UtcNow.UtcDateTime;

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<UserProfileResponse>.Ok(new UserProfileResponse(
            user.Id,
            user.Name,
            user.Email,
            user.IsEmailVerified,
            user.CreatedAtUtc));
    }
}
