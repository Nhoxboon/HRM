using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Services;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class RoleRepository(HrmDbContext db)
{
    internal Task<Role> GetActiveSystemRoleAsync(string name, CancellationToken token) =>
        db.Roles.SingleAsync(role => role.Name == name && role.IsSystem && !role.Voided, token);

    public Task<PageResponse<RoleDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        SearchQueries.PageAsync(SearchQuery(request), request, AccountQueries.MapRole, cancellationToken);

    public Task<List<Role>> SearchAllAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        SearchQuery(request).ToListAsync(cancellationToken);

    public Task<List<Role>> GetAllActiveAsync(CancellationToken cancellationToken) =>
        db.Roles.AsNoTracking().Where(role => !role.Voided).OrderBy(role => role.Name)
            .ToListAsync(cancellationToken);

    public void Add(Role role) =>
        db.Roles.Add(role);

    public ValueTask<Role?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Roles.FindAsync([id], cancellationToken);

    public Task<Role?> FindActiveAsync(Guid id, CancellationToken cancellationToken) =>
        db.Roles.SingleOrDefaultAsync(role => role.Id == id && !role.Voided, cancellationToken);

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
