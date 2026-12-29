using ForensIQ.Api.Contracts.Workspaces;
using ForensIQ.Api.Security;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;
using ForensIQ.Core.Security;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>Resolved active membership of a caller inside one workspace.</summary>
public sealed record WorkspaceMembership(int WorkspaceId, int UserId, WorkspaceRole Role, bool IsOwner)
{
    public bool CanSupervise => IsOwner || Role == WorkspaceRole.Supervisor;
}

/// <summary>
/// Single source of truth for object-level workspace authorization. Callers must treat a null
/// result as 404 so that the existence of another tenant's workspace is never revealed.
/// </summary>
public sealed class WorkspaceAccessService
{
    private readonly AppDbContext _db;

    public WorkspaceAccessService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<WorkspaceMembership?> FindMembershipAsync(
        int userId,
        int workspaceId,
        CancellationToken cancellationToken)
    {
        var ownerId = await _db.Workspaces
            .AsNoTracking()
            .Where(workspace => workspace.Id == workspaceId)
            .Select(workspace => (int?)workspace.OwnerId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (ownerId is null)
        {
            return null;
        }

        var role = await _db.WorkspaceMembers
            .AsNoTracking()
            .Where(member =>
                member.WorkspaceId == workspaceId &&
                member.UserId == userId &&
                member.IsActive)
            .Select(member => (WorkspaceRole?)member.Role)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (role is null)
        {
            return null;
        }

        return new WorkspaceMembership(workspaceId, userId, role.Value, ownerId.Value == userId);
    }
}

internal static class WorkspaceErrors
{
    internal static ServiceError NotFound() => new(
        StatusCodes.Status404NotFound,
        "Workspace not found.",
        "The workspace does not exist or you do not have access to it.");

    internal static ServiceError Forbidden() => new(
        StatusCodes.Status403Forbidden,
        "Insufficient permissions.",
        "Only workspace supervisors can perform this action.");

    internal static ServiceError InvalidInvitation() => new(
        StatusCodes.Status400BadRequest,
        "Invalid or expired invitation.",
        "The invitation is invalid, already used, revoked or expired.");
}

/// <summary>
/// Workspace lifecycle and membership management. Every method resolves membership first and returns
/// 404 for non-members before considering role, so cross-tenant probes cannot distinguish a missing
/// workspace from a forbidden one.
/// </summary>
public sealed partial class WorkspaceService
{
    private readonly AppDbContext _db;
    private readonly WorkspaceAccessService _access;
    private readonly AuditService _audit;
    private readonly IEmailSender _emailSender;
    private readonly IClock _clock;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<WorkspaceService> _logger;

    public WorkspaceService(
        AppDbContext db,
        WorkspaceAccessService access,
        AuditService audit,
        IEmailSender emailSender,
        IClock clock,
        IHostEnvironment environment,
        ILogger<WorkspaceService> logger)
    {
        _db = db;
        _access = access;
        _audit = audit;
        _emailSender = emailSender;
        _clock = clock;
        _environment = environment;
        _logger = logger;
    }

    private bool ExposeInvitationTokens =>
        _environment.IsDevelopment() || _environment.IsEnvironment("Testing");

    public async Task<ServiceResult<PagedResult<WorkspaceSummaryResponse>>> ListAsync(
        int userId,
        PageRequest pageRequest,
        CancellationToken cancellationToken)
    {
        var page = pageRequest.Normalized();

        var query =
            from member in _db.WorkspaceMembers.AsNoTracking()
            join workspace in _db.Workspaces.AsNoTracking() on member.WorkspaceId equals workspace.Id
            where member.UserId == userId && member.IsActive
            orderby workspace.Name, workspace.Id
            select new WorkspaceSummaryResponse(
                workspace.Id,
                workspace.Name,
                workspace.WorkspaceType,
                member.Role,
                workspace.OwnerId == userId,
                workspace.CreatedAtUtc);

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return ServiceResult<PagedResult<WorkspaceSummaryResponse>>.Ok(
            new PagedResult<WorkspaceSummaryResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<WorkspaceDetailResponse>> CreateAsync(
        int userId,
        string name,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;
        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();

            await using var transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);

            var workspace = new Workspace
            {
                Name = name.Trim(),
                WorkspaceType = WorkspaceType.Team,
                OwnerId = userId,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };

            _db.Workspaces.Add(workspace);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            _db.WorkspaceMembers.Add(new WorkspaceMember
            {
                WorkspaceId = workspace.Id,
                UserId = userId,
                Role = WorkspaceRole.Supervisor,
                JoinedAtUtc = now,
                IsActive = true,
            });

            _audit.Record(
                AuditAction.WorkspaceCreated,
                workspace.Id,
                userId,
                "Workspace",
                workspace.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return ServiceResult<WorkspaceDetailResponse>.Ok(new WorkspaceDetailResponse(
                workspace.Id,
                workspace.Name,
                workspace.WorkspaceType,
                workspace.OwnerId,
                WorkspaceRole.Supervisor,
                true,
                workspace.CreatedAtUtc,
                workspace.UpdatedAtUtc));
        }).ConfigureAwait(false);
    }

    public async Task<ServiceResult<WorkspaceDetailResponse>> GetAsync(
        int userId,
        int workspaceId,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<WorkspaceDetailResponse>.Fail(WorkspaceErrors.NotFound());
        }

        var workspace = await _db.Workspaces
            .AsNoTracking()
            .FirstAsync(candidate => candidate.Id == workspaceId, cancellationToken)
            .ConfigureAwait(false);

        return ServiceResult<WorkspaceDetailResponse>.Ok(new WorkspaceDetailResponse(
            workspace.Id,
            workspace.Name,
            workspace.WorkspaceType,
            workspace.OwnerId,
            membership.Role,
            membership.IsOwner,
            workspace.CreatedAtUtc,
            workspace.UpdatedAtUtc));
    }

    public async Task<ServiceResult<WorkspaceDetailResponse>> UpdateAsync(
        int userId,
        int workspaceId,
        string name,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<WorkspaceDetailResponse>.Fail(WorkspaceErrors.NotFound());
        }

        if (!membership.CanSupervise)
        {
            return ServiceResult<WorkspaceDetailResponse>.Fail(WorkspaceErrors.Forbidden());
        }

        var workspace = await _db.Workspaces
            .FirstAsync(candidate => candidate.Id == workspaceId, cancellationToken)
            .ConfigureAwait(false);

        workspace.Name = name.Trim();
        workspace.UpdatedAtUtc = _clock.UtcNow.UtcDateTime;

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<WorkspaceDetailResponse>.Ok(new WorkspaceDetailResponse(
            workspace.Id,
            workspace.Name,
            workspace.WorkspaceType,
            workspace.OwnerId,
            membership.Role,
            membership.IsOwner,
            workspace.CreatedAtUtc,
            workspace.UpdatedAtUtc));
    }

    public async Task<ServiceResult<PagedResult<WorkspaceMemberResponse>>> ListMembersAsync(
        int userId,
        int workspaceId,
        PageRequest pageRequest,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<PagedResult<WorkspaceMemberResponse>>.Fail(WorkspaceErrors.NotFound());
        }

        var page = pageRequest.Normalized();

        var query =
            from member in _db.WorkspaceMembers.AsNoTracking()
            join account in _db.Users.AsNoTracking() on member.UserId equals account.Id
            where member.WorkspaceId == workspaceId && member.IsActive
            orderby account.Name, account.Id
            select new WorkspaceMemberResponse(
                account.Id,
                account.Name,
                account.Email,
                member.Role,
                member.IsActive,
                member.JoinedAtUtc);

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return ServiceResult<PagedResult<WorkspaceMemberResponse>>.Ok(
            new PagedResult<WorkspaceMemberResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<WorkspaceMemberResponse>> UpdateMemberRoleAsync(
        int userId,
        int workspaceId,
        int targetUserId,
        WorkspaceRole role,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<WorkspaceMemberResponse>.Fail(WorkspaceErrors.NotFound());
        }

        if (!membership.CanSupervise)
        {
            return ServiceResult<WorkspaceMemberResponse>.Fail(WorkspaceErrors.Forbidden());
        }

        var target = await _db.WorkspaceMembers
            .FirstOrDefaultAsync(
                member => member.WorkspaceId == workspaceId && member.UserId == targetUserId && member.IsActive,
                cancellationToken)
            .ConfigureAwait(false);

        if (target is null)
        {
            return ServiceResult<WorkspaceMemberResponse>.Fail(WorkspaceErrors.NotFound());
        }

        var ownerId = await _db.Workspaces
            .AsNoTracking()
            .Where(workspace => workspace.Id == workspaceId)
            .Select(workspace => workspace.OwnerId)
            .FirstAsync(cancellationToken)
            .ConfigureAwait(false);

        if (targetUserId == ownerId)
        {
            return ServiceResult<WorkspaceMemberResponse>.Fail(
                StatusCodes.Status400BadRequest,
                "Owner role cannot be changed.",
                "The workspace owner always keeps the Supervisor role.");
        }

        target.Role = role;

        var account = await _db.Users
            .AsNoTracking()
            .FirstAsync(candidate => candidate.Id == targetUserId, cancellationToken)
            .ConfigureAwait(false);

        _audit.Record(
            AuditAction.WorkspaceMemberAdded,
            workspaceId,
            userId,
            "WorkspaceMember",
            targetUserId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new { role = role.ToString() });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<WorkspaceMemberResponse>.Ok(new WorkspaceMemberResponse(
            account.Id,
            account.Name,
            account.Email,
            target.Role,
            target.IsActive,
            target.JoinedAtUtc));
    }

    public async Task<ServiceResult<bool>> RemoveMemberAsync(
        int userId,
        int workspaceId,
        int targetUserId,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<bool>.Fail(WorkspaceErrors.NotFound());
        }

        if (!membership.CanSupervise)
        {
            return ServiceResult<bool>.Fail(WorkspaceErrors.Forbidden());
        }

        var target = await _db.WorkspaceMembers
            .FirstOrDefaultAsync(
                member => member.WorkspaceId == workspaceId && member.UserId == targetUserId && member.IsActive,
                cancellationToken)
            .ConfigureAwait(false);

        if (target is null)
        {
            return ServiceResult<bool>.Fail(WorkspaceErrors.NotFound());
        }

        if (targetUserId == userId)
        {
            return ServiceResult<bool>.Fail(
                StatusCodes.Status400BadRequest,
                "You cannot remove yourself.",
                "Ask another supervisor to remove you from the workspace.");
        }

        var ownerId = await _db.Workspaces
            .AsNoTracking()
            .Where(workspace => workspace.Id == workspaceId)
            .Select(workspace => workspace.OwnerId)
            .FirstAsync(cancellationToken)
            .ConfigureAwait(false);

        if (targetUserId == ownerId)
        {
            return ServiceResult<bool>.Fail(
                StatusCodes.Status400BadRequest,
                "The workspace owner cannot be removed.",
                "Transfer ownership before removing the owner.");
        }

        target.IsActive = false;

        _audit.Record(
            AuditAction.WorkspaceMemberRemoved,
            workspaceId,
            userId,
            "WorkspaceMember",
            targetUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<PagedResult<InvitationResponse>>> ListInvitationsAsync(
        int userId,
        int workspaceId,
        PageRequest pageRequest,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<PagedResult<InvitationResponse>>.Fail(WorkspaceErrors.NotFound());
        }

        if (!membership.CanSupervise)
        {
            return ServiceResult<PagedResult<InvitationResponse>>.Fail(WorkspaceErrors.Forbidden());
        }

        var now = _clock.UtcNow.UtcDateTime;
        var page = pageRequest.Normalized();

        var query = _db.WorkspaceInvitations
            .AsNoTracking()
            .Where(invitation =>
                invitation.WorkspaceId == workspaceId &&
                invitation.AcceptedAtUtc == null &&
                invitation.RevokedAtUtc == null &&
                invitation.ExpiresAtUtc > now)
            .OrderByDescending(invitation => invitation.CreatedAtUtc)
            .Select(invitation => new InvitationResponse(
                invitation.Id,
                invitation.Email,
                invitation.Role,
                invitation.CreatedAtUtc,
                invitation.ExpiresAtUtc,
                null));

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return ServiceResult<PagedResult<InvitationResponse>>.Ok(
            new PagedResult<InvitationResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<InvitationResponse>> CreateInvitationAsync(
        int userId,
        int workspaceId,
        string email,
        WorkspaceRole role,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<InvitationResponse>.Fail(WorkspaceErrors.NotFound());
        }

        if (!membership.CanSupervise)
        {
            return ServiceResult<InvitationResponse>.Fail(WorkspaceErrors.Forbidden());
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var now = _clock.UtcNow.UtcDateTime;

        var workspace = await _db.Workspaces
            .AsNoTracking()
            .FirstAsync(candidate => candidate.Id == workspaceId, cancellationToken)
            .ConfigureAwait(false);

        var existingMember = await (
                from member in _db.WorkspaceMembers
                join account in _db.Users.AsNoTracking() on member.UserId equals account.Id
                where member.WorkspaceId == workspaceId && member.IsActive && account.Email == normalizedEmail
                select (int?)member.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (existingMember is not null)
        {
            return ServiceResult<InvitationResponse>.Fail(
                StatusCodes.Status409Conflict,
                "Already a member.",
                "That person is already an active member of this workspace.");
        }

        var token = SecureTokens.Create();
        var invitation = new WorkspaceInvitation
        {
            WorkspaceId = workspaceId,
            Email = normalizedEmail,
            Role = role,
            TokenHash = SecureTokens.Hash(token),
            InvitedByUserId = userId,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(AuthenticationRules.InvitationLifetime),
        };

        var pendingInvitations = await _db.WorkspaceInvitations
            .Where(candidate =>
                candidate.WorkspaceId == workspaceId &&
                candidate.Email == normalizedEmail &&
                candidate.AcceptedAtUtc == null &&
                candidate.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var pending in pendingInvitations)
        {
            pending.RevokedAtUtc = now;
        }

        _db.WorkspaceInvitations.Add(invitation);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var invitedAccount = await _db.Users
            .AsNoTracking()
            .Where(account => account.Email == normalizedEmail)
            .Select(account => new { account.Id, account.Name })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (invitedAccount is not null)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = invitedAccount.Id,
                WorkspaceId = workspaceId,
                Type = NotificationType.InvitationReceived,
                Title = "You have a new workspace invitation",
                Body = $"You were invited to join {workspace.Name}.",
                TargetType = "WorkspaceInvitation",
                TargetId = invitation.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                IsRead = false,
                CreatedAtUtc = now,
            });
        }

        _audit.Record(
            AuditAction.InvitationSent,
            workspaceId,
            userId,
            "WorkspaceInvitation",
            invitation.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new { role = role.ToString() });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await SendEmailSafelyAsync(
            new EmailMessage(
                normalizedEmail,
                invitedAccount?.Name,
                $"Invitation to join {workspace.Name} on ForensIQ",
                $"You were invited to join the ForensIQ workspace \"{workspace.Name}\" as {role}."
                + Environment.NewLine + Environment.NewLine
                + "Use this single-use invitation code to accept:"
                + Environment.NewLine + Environment.NewLine
                + token
                + Environment.NewLine + Environment.NewLine
                + "The code expires in 7 days. If you were not expecting this message, ignore it."),
            cancellationToken).ConfigureAwait(false);

        return ServiceResult<InvitationResponse>.Ok(new InvitationResponse(
            invitation.Id,
            invitation.Email,
            invitation.Role,
            invitation.CreatedAtUtc,
            invitation.ExpiresAtUtc,
            ExposeInvitationTokens ? token : null));
    }

    public async Task<ServiceResult<bool>> RevokeInvitationAsync(
        int userId,
        int workspaceId,
        int invitationId,
        CancellationToken cancellationToken)
    {
        var membership = await _access
            .FindMembershipAsync(userId, workspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (membership is null)
        {
            return ServiceResult<bool>.Fail(WorkspaceErrors.NotFound());
        }

        if (!membership.CanSupervise)
        {
            return ServiceResult<bool>.Fail(WorkspaceErrors.Forbidden());
        }

        var invitation = await _db.WorkspaceInvitations
            .FirstOrDefaultAsync(
                candidate => candidate.Id == invitationId && candidate.WorkspaceId == workspaceId,
                cancellationToken)
            .ConfigureAwait(false);

        if (invitation is null || invitation.RevokedAtUtc is not null)
        {
            return ServiceResult<bool>.Fail(
                StatusCodes.Status404NotFound,
                "Invitation not found.",
                "The invitation does not exist.");
        }

        if (invitation.AcceptedAtUtc is not null)
        {
            return ServiceResult<bool>.Fail(
                StatusCodes.Status409Conflict,
                "Invitation already accepted.",
                "The invitation has already been used and cannot be revoked.");
        }

        invitation.RevokedAtUtc = _clock.UtcNow.UtcDateTime;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<AcceptInvitationResponse>> AcceptInvitationAsync(
        int userId,
        string token,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;
        var tokenHash = SecureTokens.Hash(token);

        var invitation = await _db.WorkspaceInvitations
            .FirstOrDefaultAsync(candidate => candidate.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (invitation is null ||
            invitation.AcceptedAtUtc is not null ||
            invitation.RevokedAtUtc is not null ||
            invitation.ExpiresAtUtc <= now)
        {
            return ServiceResult<AcceptInvitationResponse>.Fail(WorkspaceErrors.InvalidInvitation());
        }

        var account = await _db.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            .ConfigureAwait(false);

        if (account is null || !account.IsActive)
        {
            return ServiceResult<AcceptInvitationResponse>.Fail(WorkspaceErrors.InvalidInvitation());
        }

        if (!string.Equals(account.Email, invitation.Email, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<AcceptInvitationResponse>.Fail(WorkspaceErrors.InvalidInvitation());
        }

        var workspace = await _db.Workspaces
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == invitation.WorkspaceId, cancellationToken)
            .ConfigureAwait(false);

        if (workspace is null)
        {
            return ServiceResult<AcceptInvitationResponse>.Fail(WorkspaceErrors.InvalidInvitation());
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();

            await using var transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);

            var claimed = await _db.WorkspaceInvitations
                .Where(candidate =>
                    candidate.Id == invitation.Id &&
                    candidate.AcceptedAtUtc == null &&
                    candidate.RevokedAtUtc == null &&
                    candidate.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(candidate => candidate.AcceptedAtUtc, now)
                        .SetProperty(candidate => candidate.AcceptedByUserId, userId),
                    cancellationToken)
                .ConfigureAwait(false);

            if (claimed == 0)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return ServiceResult<AcceptInvitationResponse>.Fail(WorkspaceErrors.InvalidInvitation());
            }

            var member = await _db.WorkspaceMembers
                .FirstOrDefaultAsync(
                    candidate => candidate.WorkspaceId == invitation.WorkspaceId && candidate.UserId == userId,
                    cancellationToken)
                .ConfigureAwait(false);

            var effectiveRole = invitation.Role;

            if (member is null)
            {
                _db.WorkspaceMembers.Add(new WorkspaceMember
                {
                    WorkspaceId = invitation.WorkspaceId,
                    UserId = userId,
                    Role = invitation.Role,
                    InvitedByUserId = invitation.InvitedByUserId,
                    JoinedAtUtc = now,
                    IsActive = true,
                });
            }
            else
            {
                member.Role = invitation.Role;
                member.IsActive = true;
            }

            _audit.Record(
                AuditAction.InvitationAccepted,
                invitation.WorkspaceId,
                userId,
                "WorkspaceInvitation",
                invitation.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new { role = effectiveRole.ToString() });

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return ServiceResult<AcceptInvitationResponse>.Ok(new AcceptInvitationResponse(
                workspace.Id,
                workspace.Name,
                effectiveRole));
        }).ConfigureAwait(false);
    }

    private async Task SendEmailSafelyAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await _emailSender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // Never log the message body or the token it carries.
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                LogInvitationEmailFailed(_logger, exception.GetType().Name);
            }
        }
    }

    [LoggerMessage(
        EventId = 1203,
        Level = LogLevel.Warning,
        Message = "Workspace invitation email could not be written to the development drop folder ({ExceptionType}).")]
    private static partial void LogInvitationEmailFailed(ILogger logger, string exceptionType);
}
