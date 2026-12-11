using System.Linq.Expressions;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

internal sealed record DepartmentParent(Guid? ParentId);

public sealed class DepartmentRepository(HrmDbContext db)
{
    public Task<long> CountAsync(DepartmentSearchRequest request, CancellationToken cancellationToken) =>
        FilterDepartments(request).LongCountAsync(cancellationToken);

    public Task<List<Department>> ReadPageAsync(DepartmentSearchRequest request, long offset, int pageSize,
        CancellationToken cancellationToken) =>
        SortDepartments(FilterDepartments(request), request).ThenBy(item => item.Id)
            .Include(item => item.Positions.Where(position => !position.Voided))
            .Skip((int)offset).Take(pageSize).ToListAsync(cancellationToken);

    public void Add(Department department) =>
        db.Departments.Add(department);

    public Task<Department?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.Departments.Include(item => item.Positions.Where(position => !position.Voided))
            .SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken);

    public ValueTask<Department?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Departments.FindAsync([id], cancellationToken);

    public Task<List<Department>> LoadActiveForUpdateAsync(CancellationToken cancellationToken) =>
        db.Departments.Where(item => !item.Voided).ToListAsync(cancellationToken);

    internal Task<DepartmentParent?> FindActiveParentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Departments.AsNoTracking().Where(item => item.Id == id && !item.Voided)
            .Select(item => new DepartmentParent(item.ParentId)).SingleOrDefaultAsync(cancellationToken);

    private IQueryable<Department> FilterDepartments(DepartmentSearchRequest request)
    {
        var query = db.Departments.AsNoTracking().Where(item => item.Voided == (request.Voided ?? false));
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var pattern = $"%{request.Keyword.Trim()}%";
            query = query.Where(item => EF.Functions.ILike(item.Name, pattern) || EF.Functions.ILike(item.Code, pattern)
                || (item.Description != null && EF.Functions.ILike(item.Description, pattern)));
        }

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            var pattern = $"%{request.Code.Trim()}%";
            query = query.Where(item => EF.Functions.ILike(item.Code, pattern));
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var pattern = $"%{request.Name.Trim()}%";
            query = query.Where(item => EF.Functions.ILike(item.Name, pattern));
        }

        if (request.Id is Guid id)
        {
            query = query.Where(item => item.Id == id);
        }

        if (request.ParentId is Guid parentId)
        {
            query = query.Where(item => item.ParentId == parentId);
        }

        if (request.FromDate is DateTimeOffset start)
        {
            var from = start.ToUniversalTime();
            query = query.Where(item => item.CreatedAt >= from);
        }

        if (request.ToDate is DateTimeOffset end)
        {
            var to = end.ToUniversalTime();
            query = query.Where(item => item.CreatedAt <= to);
        }

        return query;
    }

    private static IOrderedQueryable<Department> SortDepartments(IQueryable<Department> query,
        DepartmentSearchRequest request)
    {
        var ascending = string.IsNullOrWhiteSpace(request.SortDirection)
            ? request.OrderBy == true
            : string.Equals(request.SortDirection, "ASC", StringComparison.OrdinalIgnoreCase);

        IOrderedQueryable<Department> OrderBy<T>(Expression<Func<Department, T>> column) =>
            ascending ? query.OrderBy(column) : query.OrderByDescending(column);

        return request.SortBy switch
        {
            "id" => OrderBy(item => item.Id),
            "code" => OrderBy(item => item.Code),
            "name" => OrderBy(item => item.Name),
            "description" => OrderBy(item => item.Description),
            "updatedAt" => OrderBy(item => item.UpdatedAt),
            _ => OrderBy(item => item.CreatedAt)
        };
    }

    public Task<List<Department>> ListActiveAsync(CancellationToken cancellationToken) =>
        db.Departments.AsNoTracking().Where(item => !item.Voided)
            .Include(item => item.Positions.Where(position => !position.Voided))
            .OrderBy(item => item.Name).ThenBy(item => item.Id).ToListAsync(cancellationToken);
}
