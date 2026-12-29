using ForensIQ.Api.Contracts.Findings;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Core.Pagination;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Case-scoped findings list and the investigator review workflow
/// (confirm / false positive / reopen with an optional note).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class FindingsController : ApiControllerBase
{
    private readonly FindingService _findings;
    private readonly ICurrentUser _currentUser;

    public FindingsController(FindingService findings, ICurrentUser currentUser)
    {
        _findings = findings;
        _currentUser = currentUser;
    }

    [HttpGet("cases/{caseId:int}/findings")]
    [ProducesResponseType(typeof(PagedResult<CaseFindingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListForCase(
        int caseId,
        [FromQuery] CaseFindingListQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _findings
            .ListForCaseAsync(userId, caseId, query, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("findings/{findingId:int}/review")]
    [ProducesResponseType(typeof(CaseFindingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Review(
        int findingId,
        [FromBody] ReviewFindingRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _findings
            .ReviewAsync(userId, findingId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }
}
