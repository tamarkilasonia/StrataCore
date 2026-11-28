namespace StrataCore.Application.Common;

/// <summary>
/// A page of a list, clamped to safe bounds so that a client can't request an unbounded page.
/// </summary>
public sealed record PageRequest
{
    public const int DefaultSize = 20;
    public const int MaxSize = 100;

    public PageRequest(int page = 1, int size = DefaultSize)
    {
        Page = Math.Max(1, page);
        Size = size <= 0 ? DefaultSize : Math.Min(size, MaxSize);
    }

    /// <summary>The 1-based page number.</summary>
    public int Page { get; }

    public int Size { get; }

    public int Skip => (Page - 1) * Size;
}

/// <summary>
/// A page of items with the total count of the list.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public int PageCount => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasNextPage => Page < PageCount;

    public bool HasPreviousPage => Page > 1;

    public PagedResult<TResult> Map<TResult>(Func<T, TResult> selector)
        => new(Items.Select(selector).ToList(), TotalCount, Page, PageSize);
}
