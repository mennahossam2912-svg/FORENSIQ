using ForensIQ.Core.Enums;

namespace ForensIQ.Api.Contracts.Workspaces;

public sealed record CreateWorkspaceRequest(string Name);

public sealed record UpdateWorkspaceRequest(string Name);

public sealed record WorkspaceSummaryResponse(
    int Id,
    string Name,
    WorkspaceType WorkspaceType,
    WorkspaceRole Role,
    bool IsOwner,
    DateTime CreatedAtUtc);

public sealed record WorkspaceDetailResponse(
    int Id,
    string Name,
    WorkspaceType WorkspaceType,
    int OwnerId,
    WorkspaceRole Role,
    bool IsOwner,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record WorkspaceMemberResponse(
    int UserId,
    string Name,
    string Email,
    WorkspaceRole Role,
    bool IsActive,
    DateTime JoinedAtUtc);

public sealed record UpdateMemberRoleRequest(WorkspaceRole Role);

public sealed record CreateInvitationRequest(string Email, WorkspaceRole Role);

public sealed record InvitationResponse(
    int Id,
    string Email,
    WorkspaceRole Role,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    string? InvitationToken);

public sealed record AcceptInvitationRequest(string Token);

public sealed record AcceptInvitationResponse(
    int WorkspaceId,
    string WorkspaceName,
    WorkspaceRole Role);
