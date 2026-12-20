using Microsoft.EntityFrameworkCore;

namespace BaoCaoDACS.Models;

public sealed class PagedResult<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;

    public PaginationModel Pagination(string key, string? search) =>
        new(Page, TotalPages, new RouteValueDictionary { [key] = search });
}

public sealed record PaginationModel(int Page, int TotalPages, RouteValueDictionary RouteValues);

public static class PagingExtensions
{
    public static (IQueryable<T> Query, int Page, int PageSize) PageQuery<T>(
        this IQueryable<T> query, int page, int pageSize, int totalCount)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling((double)totalCount / pageSize)));
        return (query.Skip((page - 1) * pageSize).Take(pageSize), page, pageSize);
    }

    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, int page, int pageSize)
    {
        var count = await query.CountAsync();
        var slice = query.PageQuery(page, pageSize, count);
        return new PagedResult<T>
        {
            Items = await slice.Query.ToListAsync(),
            Page = slice.Page,
            PageSize = slice.PageSize,
            TotalCount = count
        };
    }
}
