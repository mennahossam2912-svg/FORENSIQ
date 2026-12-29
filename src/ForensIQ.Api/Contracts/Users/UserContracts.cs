namespace ForensIQ.Api.Contracts.Users;

public sealed record UserProfileResponse(
    int Id,
    string Name,
    string Email,
    bool IsEmailVerified,
    DateTime CreatedAtUtc);

public sealed record UpdateProfileRequest(string Name);
