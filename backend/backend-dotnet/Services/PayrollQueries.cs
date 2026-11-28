using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

internal static class PayrollQueries
{
    public static IQueryable<T> Filter<T>(IQueryable<T> query, PayrollSearchRequest request)
        where T : class, IPayrollRecord
    {
        query = query.Where(item => EF.Property<bool>(item, nameof(IPayrollRecord.Voided)) == (request.Voided ?? false));
        if (request.Id is Guid id) query = query.Where(item => EF.Property<Guid>(item, nameof(IPayrollRecord.Id)) == id);
        if (request.FromDate is { } from)
        {
            var utc = from.ToUniversalTime();
            query = query.Where(item => EF.Property<DateTimeOffset>(item, nameof(IPayrollRecord.CreatedAt)) >= utc);
        }
        if (request.ToDate is { } to)
        {
            var utc = to.ToUniversalTime();
            query = query.Where(item => EF.Property<DateTimeOffset>(item, nameof(IPayrollRecord.CreatedAt)) <= utc);
        }
        return query.AsNoTracking();
    }

    public static IOrderedQueryable<T> Sort<T>(IQueryable<T> query, PayrollSearchRequest request)
        where T : class, IPayrollRecord =>
        request.SortBy == "updatedAt"
            ? SearchQueries.Sort(query, request, item => EF.Property<DateTimeOffset>(item, nameof(IPayrollRecord.UpdatedAt)))
            : SearchQueries.Sort(query, request, item => EF.Property<DateTimeOffset>(item, nameof(IPayrollRecord.CreatedAt)));

    public static IQueryable<T> Order<T>(IOrderedQueryable<T> query) where T : class, IPayrollRecord =>
        query.ThenBy(item => EF.Property<Guid>(item, nameof(IPayrollRecord.Id)));

    public static async Task<TDto[]> ListAsync<T, TDto>(IQueryable<T> query, Func<T, TDto> map,
        CancellationToken token) => (await query.ToListAsync(token)).Select(map).ToArray();

    public static async Task<T> RequireAsync<T>(IQueryable<T> query, Guid id, string entity, CancellationToken token)
        where T : class, IPayrollRecord =>
        await query.SingleOrDefaultAsync(item => EF.Property<Guid>(item, nameof(IPayrollRecord.Id)) == id &&
            !EF.Property<bool>(item, nameof(IPayrollRecord.Voided)), token)
        ?? throw new CatalogNotFoundException($"Không tìm thấy {entity}.");

    public static void Void(IPayrollRecord item)
    {
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public static Guid RequiredId(Guid? id, IdReference? reference, string field)
    {
        if (id.HasValue && reference is not null && id != reference.Id)
            throw new PersonnelValidationException($"ID {field} không khớp.");
        var chosen = id ?? reference?.Id;
        return chosen is Guid value && value != Guid.Empty ? value
            : throw new PersonnelValidationException($"Cần chọn {field}.");
    }

    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
