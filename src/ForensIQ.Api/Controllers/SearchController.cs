using ForensIQ.Api.Contracts.Search;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>Permission-scoped global search across cases, evidence, findings, runs and notifications.</summary>
[ApiController]
[Authorize]
[Route("api/v1/search")]
public sealed class SearchController : ApiControllerBase
{
    private readonly SearchService _search;
    private readonly ICurrentUser _currentUser;

    public SearchController(SearchService search, ICurrentUser currentUser)
    {
        _search = search;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType(typeof(SearchResultsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Search(
        [FromQuery] SearchQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _search.SearchAsync(userId, query, cancellationToken).ConfigureAwait(false);
        return Ok(result);
    }
}
