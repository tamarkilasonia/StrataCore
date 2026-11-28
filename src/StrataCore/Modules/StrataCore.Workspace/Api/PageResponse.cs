using StrataCore.Application.Common;

namespace StrataCore.Workspace.Api;

/// <summary>
/// A page of a list returned by the API.
/// </summary>
public sealed record PageResponse<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize, int PageCount)
{
    public static PageResponse<T> From<TSource>(PagedResult<TSource> page, Func<TSource, T> map)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(map);

        return new(page.Items.Select(map).ToList(), page.TotalCount, page.Page, page.PageSize, page.PageCount);
    }
}
