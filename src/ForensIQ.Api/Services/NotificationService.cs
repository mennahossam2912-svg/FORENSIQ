using ForensIQ.Api.Contracts.Notifications;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Pagination;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

/// <summary>
/// Read-side access to the recipient's own notifications. Rows are only ever returned for the
/// authenticated user; marking another user's notification read resolves as 404.
/// </summary>
public sealed class NotificationService
{
    private readonly AppDbContext _db;
    private readonly IClock _clock;

    public NotificationService(AppDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<ServiceResult<PagedResult<NotificationItemResponse>>> ListAsync(
        int userId,
        NotificationListQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = new PageRequest { Page = query.Page, PageSize = query.PageSize }.Normalized();
        var source = _db.Notifications.AsNoTracking().Where(notification => notification.UserId == userId);

        if (query.UnreadOnly)
        {
            source = source.Where(notification => !notification.IsRead);
        }

        var total = await source.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await source
            .OrderByDescending(notification => notification.CreatedAtUtc)
            .ThenByDescending(notification => notification.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows.Select(ToResponse).ToList();
        return ServiceResult<PagedResult<NotificationItemResponse>>.Ok(
            new PagedResult<NotificationItemResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<UnreadCountResponse>> UnreadCountAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var count = await _db.Notifications
            .AsNoTracking()
            .CountAsync(notification => notification.UserId == userId && !notification.IsRead, cancellationToken)
            .ConfigureAwait(false);

        return ServiceResult<UnreadCountResponse>.Ok(new UnreadCountResponse(count));
    }

    public async Task<ServiceResult<NotificationItemResponse>> MarkReadAsync(
        int userId,
        int notificationId,
        CancellationToken cancellationToken)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(
                candidate => candidate.Id == notificationId && candidate.UserId == userId,
                cancellationToken)
            .ConfigureAwait(false);

        if (notification is null)
        {
            return ServiceResult<NotificationItemResponse>.Fail(NotificationErrors.NotFound());
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = _clock.UtcNow.UtcDateTime;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return ServiceResult<NotificationItemResponse>.Ok(ToResponse(notification));
    }

    public async Task<ServiceResult<UnreadCountResponse>> MarkAllReadAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var unread = await _db.Notifications
            .Where(notification => notification.UserId == userId && !notification.IsRead)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.UtcNow.UtcDateTime;
        foreach (var notification in unread)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = now;
        }

        if (unread.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return ServiceResult<UnreadCountResponse>.Ok(new UnreadCountResponse(0));
    }

    private static NotificationItemResponse ToResponse(Notification notification) => new(
        notification.Id,
        (int)notification.Type,
        notification.Title,
        notification.Body,
        notification.TargetType,
        notification.TargetId,
        notification.IsRead,
        notification.CreatedAtUtc,
        notification.ReadAtUtc);
}

internal static class NotificationErrors
{
    internal static ServiceError NotFound() => new(
        StatusCodes.Status404NotFound,
        "Notification not found.",
        "The notification does not exist or you do not have access to it.");
}
