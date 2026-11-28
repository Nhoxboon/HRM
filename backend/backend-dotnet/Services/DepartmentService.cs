using System.Data;
using System.Linq.Expressions;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: chứa quy tắc cây phòng ban và truy vấn EF Core. Controller chỉ xử lý HTTP.
public sealed class DepartmentService(HrmDbContext db)
{
    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var departments = await LoadActiveDepartmentsAsync(cancellationToken);
        return departments.Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetTreeAsync(CancellationToken cancellationToken)
    {
        var departments = await LoadActiveDepartmentsAsync(cancellationToken);
        var children = departments.ToLookup(department => department.ParentId);
        return children[null].Select(department => ToTreeDto(department, children)).ToArray();
    }

    public async Task<DepartmentDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var departments = await LoadActiveDepartmentsAsync(cancellationToken);
        var department = departments.Find(item => item.Id == id) ?? throw new DepartmentNotFoundException(id);
        var parent = departments.Find(item => item.Id == department.ParentId);
        var children = departments.ToLookup(item => item.ParentId);
        return ToTreeDto(department, children) with { Parent = parent is null ? null : ToDto(parent) };
    }

    public async Task<PageResponse<DepartmentDto>> SearchAsync(DepartmentSearchRequest request,
        CancellationToken cancellationToken)
    {
        var pageIndex = Math.Max(request.PageIndex ?? 0, 0);
        var pageSize = Math.Clamp(request.PageSize ?? 10, 1, 100);
        var query = FilterDepartments(request);
        var totalElements = await query.LongCountAsync(cancellationToken);
        var totalPages = (totalElements + pageSize - 1) / pageSize;
        var offset = (long)pageIndex * pageSize;
        IReadOnlyList<DepartmentDto> content = [];

        // PostgreSQL thực hiện lọc, sắp xếp và phân trang trước khi ánh xạ DTO.
        if (offset < totalElements && offset <= int.MaxValue)
        {
            var page = await SortDepartments(query, request).ThenBy(item => item.Id)
                .Include(item => item.Positions.Where(position => !position.Voided))
                .Skip((int)offset).Take(pageSize).ToListAsync(cancellationToken);

            var departments = await LoadActiveDepartmentsAsync(cancellationToken);
            var children = departments.ToLookup(item => item.ParentId);
            content = page.Select(department => ToTreeDto(department, children)).ToArray();
        }

        var hasNext = pageIndex + 1L < totalPages;
        return new PageResponse<DepartmentDto>(content, pageIndex, pageSize, totalElements, totalPages,
            First: pageIndex == 0, Last: !hasNext, HasNext: hasNext, HasPrevious: pageIndex > 0);
    }

    public async Task<DepartmentDto> CreateAsync(SaveDepartmentRequest request, CancellationToken cancellationToken)
    {
        // Validate và ghi trong cùng transaction để hai request đồng thời giữ cây nhất quán.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var id = Guid.NewGuid();
        await ValidateParentAsync(id, request.ParentId, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var department = new Department
        {
            Id = id,
            Code = string.IsNullOrWhiteSpace(request.Code) ? $"DEPT-{id:N}" : request.Code.Trim(),
            Name = request.Name.Trim(),
            Description = request.Description,
            ParentId = request.ParentId,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Departments.Add(department);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(department);
    }

    public async Task<DepartmentDto> UpdateAsync(Guid id, SaveDepartmentRequest request,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var department = await db.Departments.Include(item => item.Positions.Where(position => !position.Voided))
            .SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken)
            ?? throw new DepartmentNotFoundException(id);
        await ValidateParentAsync(id, request.ParentId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            department.Code = request.Code.Trim();
        }

        department.Name = request.Name.Trim();
        department.Description = request.Description;
        department.ParentId = request.ParentId;
        department.UpdatedAt = DateTimeOffset.UtcNow;

        // EF theo dõi Entity đọc từ DbContext và tạo UPDATE khi SaveChangesAsync được gọi.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(department);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var department = await db.Departments.FindAsync([id], cancellationToken)
            ?? throw new DepartmentNotFoundException(id);
        if (department.Voided)
        {
            return;
        }

        var activeDepartments = await db.Departments.Where(item => !item.Voided).ToListAsync(cancellationToken);
        var children = activeDepartments.ToLookup(item => item.ParentId);
        var pending = new Stack<Department>();
        pending.Push(department);
        var now = DateTimeOffset.UtcNow;

        while (pending.TryPop(out var item))
        {
            if (item.Voided)
            {
                continue;
            }

            item.Voided = true;
            item.UpdatedAt = now;
            foreach (var child in children[item.Id])
            {
                pending.Push(child);
            }
        }

        // Xóa mềm cả nhánh bằng một lần lưu, nên lỗi ghi sẽ rollback cả nhánh.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task ValidateParentAsync(Guid departmentId, Guid? parentId, CancellationToken cancellationToken)
    {
        var visited = new HashSet<Guid> { departmentId };
        while (parentId is Guid id)
        {
            if (!visited.Add(id))
            {
                throw new DepartmentValidationException("Phòng ban không thể là cha của chính nó hoặc thuộc nhánh con của nó.");
            }

            var parent = await db.Departments.AsNoTracking().Where(item => item.Id == id && !item.Voided)
                .Select(item => new { item.ParentId }).SingleOrDefaultAsync(cancellationToken)
                ?? throw new DepartmentNotFoundException(id, isParent: true);
            parentId = parent.ParentId;
        }
    }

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

    private Task<List<Department>> LoadActiveDepartmentsAsync(CancellationToken cancellationToken) =>
        db.Departments.AsNoTracking().Where(item => !item.Voided)
            .Include(item => item.Positions.Where(position => !position.Voided))
            .OrderBy(item => item.Name).ThenBy(item => item.Id).ToListAsync(cancellationToken);

    private static DepartmentDto ToDto(Department department) => new(department.Id, department.Code,
        department.Name, department.Description, department.ParentId, department.Voided,
        department.CreatedAt, department.UpdatedAt,
        Positions: department.Positions.OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Select(item => new PositionSummaryDto(item.Id, item.Code, item.Name, item.Description, item.IsMain)).ToArray())
    { CreatedBy = department.CreatedBy, UpdatedBy = department.UpdatedBy };

    private static DepartmentDto ToTreeDto(Department department, ILookup<Guid?, Department> children) =>
        ToDto(department) with
        {
            SubRows = children[department.Id].Select(child => ToTreeDto(child, children)).ToArray()
        };
}
