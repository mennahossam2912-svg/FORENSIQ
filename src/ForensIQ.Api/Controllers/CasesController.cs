using ForensIQ.Api.Contracts.Cases;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Core.Pagination;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Case lifecycle, assignments and history. Object-level rules live in <see cref="CaseService"/>
/// and <see cref="HistoryService"/>: a non-member, or an investigator without an active assignment,
/// always receives 404; a confirmed investigator who attempts a supervisor action receives 403.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/cases")]
public sealed class CasesController : ApiControllerBase
{
    private readonly CaseService _cases;
    private readonly HistoryService _history;
    private readonly ICurrentUser _currentUser;

    public CasesController(CaseService cases, HistoryService history, ICurrentUser currentUser)
    {
        _cases = cases;
        _history = history;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CaseSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] CaseListQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var filter = new CaseListFilter(
            query.WorkspaceId,
            query.Search,
            query.Status,
            query.Priority,
            query.InvestigatorId,
            query.CreatedFromUtc,
            query.CreatedToUtc,
            query.Sort,
            query.Direction,
            new PageRequest { Page = query.Page, PageSize = query.PageSize });

        var result = await _cases.ListAsync(userId, filter, cancellationToken).ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CaseDetailResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateCaseRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _cases
            .CreateAsync(userId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded
            ? CreatedAtAction(
                nameof(Get),
                new { caseId = result.Value!.Case.Id },
                result.Value)
            : ProblemFrom(result.Error!);
    }

    [HttpGet("{caseId:int}")]
    [ProducesResponseType(typeof(CaseDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int caseId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _cases.GetAsync(userId, caseId, cancellationToken).ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPut("{caseId:int}")]
    [ProducesResponseType(typeof(CaseDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int caseId,
        [FromBody] UpdateCaseRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _cases
            .UpdateAsync(userId, caseId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPatch("{caseId:int}/status")]
    [ProducesResponseType(typeof(CaseDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(
        int caseId,
        [FromBody] ChangeCaseStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _cases
            .ChangeStatusAsync(userId, caseId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpDelete("{caseId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int caseId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _cases.DeleteAsync(userId, caseId, cancellationToken).ConfigureAwait(false);

        return result.Succeeded ? NoContent() : ProblemFrom(result.Error!);
    }

    [HttpPost("{caseId:int}/assignments")]
    [ProducesResponseType(typeof(CaseAssigneeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Assign(
        int caseId,
        [FromBody] AssignInvestigatorRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _cases
            .AssignAsync(userId, caseId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpDelete("{caseId:int}/assignments/{investigatorId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unassign(
        int caseId,
        int investigatorId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _cases
            .UnassignAsync(userId, caseId, investigatorId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? NoContent() : ProblemFrom(result.Error!);
    }

    [HttpGet("{caseId:int}/history")]
    [ProducesResponseType(typeof(PagedResult<CaseHistoryItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> History(
        int caseId,
        [FromQuery] CaseHistoryQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _history
            .GetCaseHistoryAsync(userId, caseId, query, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }
}
