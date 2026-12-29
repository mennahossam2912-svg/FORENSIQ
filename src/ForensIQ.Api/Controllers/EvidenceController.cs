using ForensIQ.Api.Contracts.Evidence;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Core.Pagination;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Resumable evidence upload, integrity verification, custody reads and honest raw-dump deletion.
/// Controllers stay thin: every object-level rule is enforced again in the application services.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class EvidenceController : ApiControllerBase
{
    private readonly EvidenceService _evidence;
    private readonly RawDumpDeletionService _deletion;
    private readonly ICurrentUser _currentUser;

    public EvidenceController(
        EvidenceService evidence,
        RawDumpDeletionService deletion,
        ICurrentUser currentUser)
    {
        _evidence = evidence;
        _deletion = deletion;
        _currentUser = currentUser;
    }

    [HttpGet("cases/{caseId:int}/evidence")]
    [ProducesResponseType(typeof(PagedResult<EvidenceSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(
        int caseId,
        [FromQuery] EvidenceListQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .ListAsync(userId, caseId, query, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("cases/{caseId:int}/evidence/uploads")]
    [ProducesResponseType(typeof(UploadStartResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Start(
        int caseId,
        [FromBody] StartUploadRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .StartAsync(userId, caseId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded
            ? CreatedAtAction(
                nameof(GetSession),
                new { sessionId = result.Value!.Session.Id },
                result.Value)
            : ProblemFrom(result.Error!);
    }

    [HttpGet("evidence/uploads/{sessionId:int}")]
    [ProducesResponseType(typeof(UploadSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSession(
        int sessionId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .GetSessionAsync(userId, sessionId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("evidence/uploads/{sessionId:int}/chunks")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(UploadSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UploadChunk(
        int sessionId,
        [FromForm] ChunkUploadRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .UploadChunkAsync(userId, sessionId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("evidence/uploads/{sessionId:int}/complete")]
    [ProducesResponseType(typeof(UploadCompleteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Complete(
        int sessionId,
        [FromBody] CompleteUploadRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .CompleteAsync(userId, sessionId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpDelete("evidence/uploads/{sessionId:int}")]
    [ProducesResponseType(typeof(UploadSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Abort(int sessionId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .AbortAsync(userId, sessionId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("evidence/{evidenceId:int}")]
    [ProducesResponseType(typeof(EvidenceDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int evidenceId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .GetAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("evidence/{evidenceId:int}/verify")]
    [ProducesResponseType(typeof(EvidenceSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Verify(int evidenceId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .VerifyAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("evidence/{evidenceId:int}/download")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Download(int evidenceId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .DownloadAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return ProblemFrom(result.Error!);
        }

        var download = result.Value!;
        return File(download.Content, download.ContentType, download.FileName, enableRangeProcessing: true);
    }

    [HttpGet("evidence/{evidenceId:int}/custody")]
    [ProducesResponseType(typeof(EvidenceCustodyPageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Custody(
        int evidenceId,
        [FromQuery] EvidenceCustodyQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .GetCustodyAsync(userId, evidenceId, query, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpDelete("evidence/{evidenceId:int}")]
    [ProducesResponseType(typeof(EvidenceSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int evidenceId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .DeleteAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("evidence/{evidenceId:int}/raw-dump/deletion")]
    [ProducesResponseType(typeof(RawDumpDeletionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRawDump(int evidenceId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _evidence
            .DeleteRawDumpAsync(userId, evidenceId, _deletion, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }
}
