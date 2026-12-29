namespace ForensIQ.Core.Pagination;

/// <summary>
/// Validated pagination request. Every list endpoint accepts this shape and clamps to a hard
/// maximum page size of 100.
/// </summary>
public sealed record PageRequest
{
    public const int MaxPageSize = 100;
    public const int DefaultPageSize = 20;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;

    public PageRequest Normalized()
    {
        var page = Page < 1 ? 1 : Page;
        var pageSize = PageSize < 1 ? DefaultPageSize : Math.Min(PageSize, MaxPageSize);
        return this with { Page = page, PageSize = pageSize };
    }

    public int Skip => (Normalized().Page - 1) * Normalized().PageSize;
}
