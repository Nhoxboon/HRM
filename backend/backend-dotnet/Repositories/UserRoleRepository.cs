using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class UserRoleRepository(HrmDbContext db)
{
    public Task<PageResponse<UserRoleDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken)
    {
        var query = db.UserRoles.AsNoTracking().Include(item => item.User).Include(item => item.Role)
            .Where(item => item.Voided == (request.Voided ?? false) && !item.User.Voided && !item.Role.Voided);
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.UserId is Guid userId) query = query.Where(item => item.UserId == userId);
        if (request.RoleId is Guid roleId) query = query.Where(item => item.RoleId == roleId);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.User.Username, keyword) ||
                EF.Functions.ILike(item.Role.Name, keyword));
        var ordered = request.SortBy switch
        {
            "username" => SearchQueries.Sort(query, request, item => item.User.Username),
            "roleName" => SearchQueries.Sort(query, request, item => item.Role.Name),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        };
        return SearchQueries.PageAsync(ordered.ThenBy(item => item.Id), request, AccountQueries.MapAssignment, cancellationToken);
    }

    public Task<AppUser?> FindActiveUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(item => item.Id == userId && !item.Voided, cancellationToken);

    public Task<Role?> FindActiveRoleAsync(Guid roleId, CancellationToken cancellationToken) =>
        db.Roles.SingleOrDefaultAsync(item => item.Id == roleId && !item.Voided, cancellationToken);

    public Task<UserRole?> FindAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken) =>
        db.UserRoles.SingleOrDefaultAsync(item =>
            item.UserId == userId && item.RoleId == roleId, cancellationToken);

    public void Add(UserRole assignment) =>
        db.UserRoles.Add(assignment);

    public Task<UserRole?> FindForRevocationAsync(Guid id, CancellationToken cancellationToken) =>
        db.UserRoles.Include(item => item.Role).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<bool> IsLastActiveAdminAsync(Guid userId, CancellationToken cancellationToken)
    {
        var admins = db.UserRoles.Where(item =>
            !item.Voided && !item.User.Voided && !item.Role.Voided && item.Role.Name == HrmRoles.Admin);
        return await admins.AnyAsync(item => item.UserId == userId, cancellationToken) &&
            !await admins.AnyAsync(item => item.UserId != userId, cancellationToken);
    }
}
