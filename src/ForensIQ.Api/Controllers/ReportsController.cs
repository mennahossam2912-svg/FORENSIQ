using ForensIQ.Api.Contracts.Reports;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Core.Pagination;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Per-case report generation. Each generation stores an immutable versioned snapshot of
/// the case's real data; list/get are scoped through case access checks.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ReportsController : ApiControllerBase
{
    private readonly ReportService _reports;
    private readonly ICurrentUser _currentUser;

    public ReportsController(ReportService reports, ICurrentUser currentUser)
    {
        _reports = reports;
        _currentUser = currentUser;
    }

    [HttpGet("cases/{caseId:int}/reports")]
    [ProducesResponseType(typeof(PagedResult<ReportListItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListForCase(
        int caseId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _reports
            .ListForCaseAsync(userId, caseId, page, pageSize, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("cases/{caseId:int}/reports")]
    [ProducesResponseType(typeof(ReportDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Generate(
        int caseId,
        [FromBody] GenerateReportRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _reports
            .GenerateAsync(userId, caseId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("reports/{reportId:int}")]
    [ProducesResponseType(typeof(ReportDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int reportId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _reports.GetAsync(userId, reportId, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }
}
