using ForensIQ.Api.Contracts.Cases;
using ForensIQ.Api.Contracts.Workspaces;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Core.Pagination;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Workspace and membership management. Object-level authorization lives in
/// <see cref="WorkspaceService"/>: a non-member always receives 404, a member without the required
/// role receives 403.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/workspaces")]
public sealed class WorkspacesController : ApiControllerBase
{
    private readonly WorkspaceService _workspaces;
    private readonly HistoryService _history;
    private readonly ICurrentUser _currentUser;

    public WorkspacesController(
        WorkspaceService workspaces,
        HistoryService history,
        ICurrentUser currentUser)
    {
        _workspaces = workspaces;
        _history = history;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<WorkspaceSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .ListAsync(userId, new PageRequest { Page = page, PageSize = pageSize }, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost]
    [ProducesResponseType(typeof(WorkspaceDetailResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] CreateWorkspaceRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .CreateAsync(userId, request.Name, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded
            ? CreatedAtAction(nameof(Get), new { workspaceId = result.Value!.Id }, result.Value)
            : ProblemFrom(result.Error!);
    }

    [HttpGet("{workspaceId:int}")]
    [ProducesResponseType(typeof(WorkspaceDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int workspaceId, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .GetAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPut("{workspaceId:int}")]
    [ProducesResponseType(typeof(WorkspaceDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int workspaceId,
        [FromBody] UpdateWorkspaceRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .UpdateAsync(userId, workspaceId, request.Name, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("{workspaceId:int}/members")]
    [ProducesResponseType(typeof(PagedResult<WorkspaceMemberResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListMembers(
        int workspaceId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .ListMembersAsync(
                userId,
                workspaceId,
                new PageRequest { Page = page, PageSize = pageSize },
                cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPut("{workspaceId:int}/members/{userId:int}/role")]
    [ProducesResponseType(typeof(WorkspaceMemberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMemberRole(
        int workspaceId,
        int userId,
        [FromBody] UpdateMemberRoleRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } callerId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .UpdateMemberRoleAsync(callerId, workspaceId, userId, request.Role, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpDelete("{workspaceId:int}/members/{userId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(
        int workspaceId,
        int userId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } callerId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .RemoveMemberAsync(callerId, workspaceId, userId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? NoContent() : ProblemFrom(result.Error!);
    }

    [HttpGet("{workspaceId:int}/invitations")]
    [ProducesResponseType(typeof(PagedResult<InvitationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListInvitations(
        int workspaceId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .ListInvitationsAsync(
                userId,
                workspaceId,
                new PageRequest { Page = page, PageSize = pageSize },
                cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpPost("{workspaceId:int}/invitations")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateInvitation(
        int workspaceId,
        [FromBody] CreateInvitationRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .CreateInvitationAsync(userId, workspaceId, request.Email, request.Role, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded
            ? Created($"/api/v1/workspaces/{workspaceId}/invitations", result.Value)
            : ProblemFrom(result.Error!);
    }

    [HttpDelete("{workspaceId:int}/invitations/{invitationId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeInvitation(
        int workspaceId,
        int invitationId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .RevokeInvitationAsync(userId, workspaceId, invitationId, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? NoContent() : ProblemFrom(result.Error!);
    }

    [HttpPost("invitations/accept")]
    [ProducesResponseType(typeof(AcceptInvitationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AcceptInvitation(
        [FromBody] AcceptInvitationRequest request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _workspaces
            .AcceptInvitationAsync(userId, request.Token, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }

    [HttpGet("{workspaceId:int}/history")]
    [ProducesResponseType(typeof(PagedResult<WorkspaceHistoryItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> History(
        int workspaceId,
        [FromQuery] WorkspaceHistoryQuery query,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var result = await _history
            .GetWorkspaceHistoryAsync(userId, workspaceId, query, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded ? Ok(result.Value) : ProblemFrom(result.Error!);
    }
}
