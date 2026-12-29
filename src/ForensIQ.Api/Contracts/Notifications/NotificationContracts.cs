using ForensIQ.Core.Pagination;

namespace ForensIQ.Api.Contracts.Notifications;

/// <summary>One notification as shown to its recipient. Type is the numeric NotificationType value.</summary>
public sealed record NotificationItemResponse(
    int Id,
    int Type,
    string Title,
    string Body,
    string? TargetType,
    string? TargetId,
    bool IsRead,
    DateTime CreatedAtUtc,
    DateTime? ReadAtUtc);

/// <summary>Query string accepted by the paginated notification list.</summary>
public sealed record NotificationListQuery
{
    public bool UnreadOnly { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = PageRequest.DefaultPageSize;
}

/// <summary>Number of notifications the caller has not marked as read.</summary>
public sealed record UnreadCountResponse(int Count);
