using ForensIQ.Api.Contracts.Analysis;
using ForensIQ.Api.Middleware;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Core.Pagination;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class AnalysisController : ApiControllerBase
{
    private readonly AnalysisService _service;
    private readonly ICurrentUser _currentUser;

    public AnalysisController(AnalysisService service, ICurrentUser currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    [HttpPost("evidence/{evidenceId:int}/analysis")]
    [ProducesResponseType(typeof(AnalysisStartResponse), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Start(
        int evidenceId,
        [FromBody] StartAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var correlationId = CorrelationIdMiddleware.GetCorrelationId(HttpContext);
        var result = await _service
            .StartAsync(userId, evidenceId, request, correlationId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded
            ? AcceptedAtAction(nameof(GetStatus), new { runId = result.Value!.AnalysisRunId }, result.Value)
            : ProblemFrom(result.Error!);
    }

    [HttpGet("analysis-runs/{runId:int}")]
    [ProducesResponseType(typeof(AnalysisStatusResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(int runId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _service.GetStatusAsync(userId, runId, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("cases/{caseId:int}/analysis-runs")]
    [ProducesResponseType(typeof(PagedResult<AnalysisRunSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        int caseId,
        [FromQuery] AnalysisListQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _service.ListAsync(userId, caseId, query, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("analysis-runs/{runId:int}/results")]
    [ProducesResponseType(typeof(AnalysisResultsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetResults(
        int runId,
        [FromQuery] AnalysisResultsQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _service.GetResultsAsync(userId, runId, query, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("analysis-runs/{runId:int}/artifacts")]
    [ProducesResponseType(typeof(PagedResult<NormalizedArtifactResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListArtifacts(
        int runId,
        [FromQuery] ArtifactListQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _service
            .ListArtifactsAsync(userId, runId, query, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("analysis-runs/{runId:int}/cancel")]
    [ProducesResponseType(typeof(AnalysisStatusResponse), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Cancel(int runId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _service.CancelAsync(userId, runId, cancellationToken).ConfigureAwait(false);
        return result.Succeeded
            ? AcceptedAtAction(nameof(GetStatus), new { runId }, result.Value)
            : ProblemFrom(result.Error!);
    }

    [HttpPost("analysis-runs/{runId:int}/retry")]
    [ProducesResponseType(typeof(AnalysisStartResponse), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Retry(int runId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _service.RetryAsync(userId, runId, cancellationToken).ConfigureAwait(false);
        return result.Succeeded
            ? AcceptedAtAction(nameof(GetStatus), new { runId }, result.Value)
            : ProblemFrom(result.Error!);
    }
}
