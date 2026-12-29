using ForensIQ.Api.Contracts.Cases;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Read-only dashboard aggregates for the signed-in user. The response is scoped by the caller's
/// workspace roles; metrics whose backend does not exist yet are listed in
/// <see cref="DashboardSummaryResponse.UnavailableMetrics"/> instead of being invented.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/dashboard")]
public sealed class DashboardController : ApiControllerBase
{
    private readonly DashboardService _dashboard;
    private readonly ICurrentUser _currentUser;

    public DashboardController(DashboardService dashboard, ICurrentUser currentUser)
    {
        _dashboard = dashboard;
        _currentUser = currentUser;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(DashboardSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var summary = await _dashboard
            .GetSummaryAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        return Ok(summary);
    }
}
