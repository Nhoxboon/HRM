using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: các tên vai trò hệ thống là một phần của policy. Chỉ phần mô tả của chúng có thể sửa.
public sealed class RoleService(HrmDbContext db)
{
    public Task<PageResponse<RoleDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        SearchQueries.PageAsync(SearchQuery(request), request, AccountQueries.MapRole, cancellationToken);

    public async Task<IReadOnlyList<RoleDto>> ExportAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        (await SearchQuery(request).ToListAsync(cancellationToken)).Select(AccountQueries.MapRole).ToArray();

    public async Task<IReadOnlyList<RoleDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await db.Roles.AsNoTracking().Where(role => !role.Voided).OrderBy(role => role.Name)
            .ToListAsync(cancellationToken)).Select(AccountQueries.MapRole).ToArray();

    public async Task<RoleDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        AccountQueries.MapRole(await FindAsync(id, cancellationToken));

    public async Task<RoleDto> SaveAsync(Guid? id, SaveRoleRequest request, CancellationToken cancellationToken)
    {
        var role = id.HasValue ? await FindAsync(id.Value, cancellationToken) : new Role();
        var name = request.Name.Trim();
        if (role.IsSystem && role.Name != name)
            throw new AccountException(AccountError.Validation, "Tên vai trò hệ thống không thể thay đổi.");
        role.Name = name;
        role.NormalizedName = AccountQueries.Normalize(name);
        role.Description = request.Description;
        role.UpdatedAt = DateTimeOffset.UtcNow;
        if (!id.HasValue) db.Roles.Add(role);
        await db.SaveChangesAsync(cancellationToken);
        return AccountQueries.MapRole(role);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await db.Roles.FindAsync([id], cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò.");
        if (role.IsSystem)
            throw new AccountException(AccountError.Validation, "Vai trò hệ thống không thể xóa.");
        if (role.Voided) return;
        role.Voided = true;
        role.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Role> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Roles.SingleOrDefaultAsync(role => role.Id == id && !role.Voided, cancellationToken)
        ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò.");

    private IQueryable<Role> SearchQuery(AccountSearchRequest request)
    {
        var query = db.Roles.AsNoTracking().Where(role => role.Voided == (request.Voided ?? false));
        if (request.Id is Guid id) query = query.Where(role => role.Id == id);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(role => EF.Functions.ILike(role.Name, keyword) ||
                (role.Description != null && EF.Functions.ILike(role.Description, keyword)));
        if (SearchQueries.Pattern(request.Name) is { } name)
            query = query.Where(role => EF.Functions.ILike(role.Name, name));
        if (SearchQueries.Pattern(request.Description) is { } description)
            query = query.Where(role => role.Description != null && EF.Functions.ILike(role.Description, description));
        if (request.FromDate is { } start)
        {
            var from = start.ToUniversalTime();
            query = query.Where(role => role.CreatedAt >= from);
        }
        if (request.ToDate is { } end)
        {
            var to = end.ToUniversalTime();
            query = query.Where(role => role.CreatedAt <= to);
        }
        return (request.SortBy switch
        {
            "name" => SearchQueries.Sort(query, request, role => role.Name),
            "description" => SearchQueries.Sort(query, request, role => role.Description),
            "updatedAt" => SearchQueries.Sort(query, request, role => role.UpdatedAt),
            "id" => SearchQueries.Sort(query, request, role => role.Id),
            _ => SearchQueries.Sort(query, request, role => role.CreatedAt)
        }).ThenBy(role => role.Id);
    }
}
