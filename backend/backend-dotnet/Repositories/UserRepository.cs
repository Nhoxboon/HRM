using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Services;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class UserRepository(HrmDbContext db)
{
    internal Task<bool> HasUsernameAsync(string normalizedUsername, CancellationToken token) =>
        db.Users.AnyAsync(user => user.NormalizedUsername == normalizedUsername, token);

    public Task<PageResponse<UserDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        SearchQueries.PageAsync(SearchQuery(request), request, AccountQueries.MapUser, cancellationToken);

    public Task<List<AppUser>> SearchAllAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        SearchQuery(request).ToListAsync(cancellationToken);

    public Task<List<AppUser>> GetAllActiveAsync(CancellationToken cancellationToken) =>
        IncludeRoles(db.Users.AsNoTracking()).Where(user => !user.Voided)
            .OrderBy(user => user.Username).ToListAsync(cancellationToken);

    public Task<Person?> FindActivePersonAsync(Guid id, CancellationToken cancellationToken) =>
        db.Persons.SingleOrDefaultAsync(person => person.Id == id && !person.Voided, cancellationToken);

    public void Add(AppUser user) =>
        db.Users.Add(user);

    public ValueTask<AppUser?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.FindAsync([id], cancellationToken);

    public Task<List<Role>> FindActiveRolesAsync(HashSet<Guid> roleIds, CancellationToken cancellationToken) =>
        db.Roles.Where(role => roleIds.Contains(role.Id) && !role.Voided).ToListAsync(cancellationToken);

    private IQueryable<AppUser> SearchQuery(AccountSearchRequest request)
    {
        var query = IncludeRoles(db.Users.AsNoTracking()).Where(user => user.Voided == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(user => EF.Functions.ILike(user.Username, keyword) || EF.Functions.ILike(user.Email, keyword));
        if (SearchQueries.Pattern(request.Username) is { } username)
            query = query.Where(user => EF.Functions.ILike(user.Username, username));
        if (SearchQueries.Pattern(request.Email) is { } email)
            query = query.Where(user => EF.Functions.ILike(user.Email, email));
        if (request.RoleId is Guid roleId)
            query = query.Where(user => user.Roles.Any(item => item.RoleId == roleId && !item.Voided && !item.Role.Voided));
        if (request.Id is Guid id) query = query.Where(user => user.Id == id);
        if (request.FromDate is { } start)
        {
            var from = start.ToUniversalTime();
            query = query.Where(user => user.CreatedAt >= from);
        }
        if (request.ToDate is { } end)
        {
            var to = end.ToUniversalTime();
            query = query.Where(user => user.CreatedAt <= to);
        }
        return (request.SortBy switch
        {
            "username" => SearchQueries.Sort(query, request, user => user.Username),
            "email" => SearchQueries.Sort(query, request, user => user.Email),
            "updatedAt" => SearchQueries.Sort(query, request, user => user.UpdatedAt),
            "lastLoginTime" => SearchQueries.Sort(query, request, user => user.LastLoginTime),
            "id" => SearchQueries.Sort(query, request, user => user.Id),
            _ => SearchQueries.Sort(query, request, user => user.CreatedAt)
        }).ThenBy(user => user.Id);
    }

    private static IQueryable<AppUser> IncludeRoles(IQueryable<AppUser> query) =>
        query.Include(user => user.Person).Include(user => user.Roles).ThenInclude(item => item.Role);

    private static async Task<AppUser> FindActiveAsync(IQueryable<AppUser> query, Guid id, CancellationToken cancellationToken) =>
        await query.SingleOrDefaultAsync(user => user.Id == id && !user.Voided, cancellationToken)
        ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy người dùng.");

    public Task<AppUser> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        FindActiveAsync(IncludeRoles(db.Users.AsNoTracking()), id, cancellationToken);

    public Task<AppUser> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        FindActiveAsync(IncludeRoles(db.Users), id, cancellationToken);
}
