using System.Linq.Expressions;
using backend_dotnet.Contracts;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

internal static class SearchQueries
{
    public static string? Pattern(string? value) => string.IsNullOrWhiteSpace(value) ? null : $"%{value.Trim()}%";

    public static IOrderedQueryable<T> Sort<T, TValue>(IQueryable<T> query, SearchPageRequest request,
        Expression<Func<T, TValue>> field)
    {
        var ascending = string.IsNullOrWhiteSpace(request.SortDirection)
            ? request.OrderBy == true
            : string.Equals(request.SortDirection, "ASC", StringComparison.OrdinalIgnoreCase);
        return ascending ? query.OrderBy(field) : query.OrderByDescending(field);
    }

    public static async Task<PageResponse<TDto>> PageAsync<T, TDto>(IQueryable<T> query,
        SearchPageRequest request, Func<T, TDto> map, CancellationToken cancellationToken)
    {
        var index = Math.Max(request.PageIndex ?? 0, 0);
        var size = Math.Clamp(request.PageSize ?? 10, 1, 100);
        var total = await query.LongCountAsync(cancellationToken);
        var pages = (total + size - 1) / size;
        var offset = (long)index * size;
        TDto[] content = offset < total && offset <= int.MaxValue
            ? (await query.Skip((int)offset).Take(size).ToListAsync(cancellationToken)).Select(map).ToArray()
            : [];
        var next = index + 1L < pages;
        return new PageResponse<TDto>(content, index, size, total, pages, index == 0, !next, next, index > 0);
    }
}
