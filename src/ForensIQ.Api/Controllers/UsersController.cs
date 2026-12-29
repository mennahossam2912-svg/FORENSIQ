using ForensIQ.Api.Contracts.Users;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/users")]
public sealed class UsersController : ApiControllerBase
{
    private readonly UserService _users;
    private readonly ICurrentUser _currentUser;

    public UsersController(UserService users, ICurrentUser currentUser)
    {
        _users = users;
        _currentUser = currentUser;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _users.GetProfileAsync(userId, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _users
            .UpdateProfileAsync(userId, request.Name, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }
}
