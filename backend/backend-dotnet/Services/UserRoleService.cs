using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: một cặp UserId và RoleId có một bản ghi. Cấp lại vai trò sẽ khôi phục bản ghi đã thu hồi.
public sealed class UserRoleService(HrmDbContext db)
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

    public async Task<UserRoleDto> GrantAsync(AssignRoleRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty || request.RoleId == Guid.Empty)
            throw new AccountException(AccountError.Validation, "Cần cung cấp userId và roleId.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == request.UserId && !item.Voided, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy người dùng.");
        var role = await db.Roles.SingleOrDefaultAsync(item => item.Id == request.RoleId && !item.Voided, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò.");
        var assignment = await db.UserRoles.SingleOrDefaultAsync(item =>
            item.UserId == user.Id && item.RoleId == role.Id, cancellationToken);
        if (assignment is null)
        {
            assignment = new UserRole { UserId = user.Id, RoleId = role.Id, User = user, Role = role };
            db.UserRoles.Add(assignment);
        }
        else if (assignment.Voided)
        {
            assignment.Voided = false;
            assignment.UpdatedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            throw new AccountException(AccountError.Validation, "Người dùng đã có vai trò này.");
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AccountQueries.MapAssignment(assignment);
    }

    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var assignment = await db.UserRoles.Include(item => item.Role).SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò đã gán.");
        if (assignment.Voided) return;
        if (assignment.Role.Name == HrmRoles.Admin)
            await AccountQueries.ProtectLastAdminAsync(db, assignment.UserId, cancellationToken);
        assignment.Voided = true;
        assignment.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
