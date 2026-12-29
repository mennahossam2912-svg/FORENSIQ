using ForensIQ.Api.Contracts.Assistant;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Case-scoped investigation assistant. Conversations persist per user per case;
/// replies are produced by the rule-based context engine (no external model configured).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/cases/{caseId:int}/assistant")]
public sealed class AssistantController : ApiControllerBase
{
    private readonly AssistantService _assistant;
    private readonly ICurrentUser _currentUser;

    public AssistantController(AssistantService assistant, ICurrentUser currentUser)
    {
        _assistant = assistant;
        _currentUser = currentUser;
    }

    [HttpGet("conversations")]
    [ProducesResponseType(typeof(IReadOnlyList<AssistantConversationItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListConversations(int caseId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _assistant
            .ListConversationsAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("conversations/{conversationId:int}")]
    [ProducesResponseType(typeof(AssistantConversationDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetConversation(
        int caseId,
        int conversationId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _assistant
            .GetConversationAsync(userId, caseId, conversationId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("messages")]
    [ProducesResponseType(typeof(SendAssistantMessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendMessage(
        int caseId,
        [FromBody] SendAssistantMessageRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _assistant
            .SendMessageAsync(userId, caseId, request, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }
}
