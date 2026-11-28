using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: quản lý tài khoản và cập nhật danh sách vai trò trong cùng transaction.
public sealed class UserService(HrmDbContext db, IPasswordHasher<AppUser> passwords)
{
    public Task<PageResponse<UserDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        SearchQueries.PageAsync(SearchQuery(request), request, AccountQueries.MapUser, cancellationToken);

    public async Task<IReadOnlyList<UserDto>> ExportAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        (await SearchQuery(request).ToListAsync(cancellationToken)).Select(AccountQueries.MapUser).ToArray();

    public async Task<IReadOnlyList<UserDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await IncludeRoles(db.Users.AsNoTracking()).Where(user => !user.Voided)
            .OrderBy(user => user.Username).ToListAsync(cancellationToken)).Select(AccountQueries.MapUser).ToArray();

    public async Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        AccountQueries.MapUser(await FindActiveAsync(IncludeRoles(db.Users.AsNoTracking()), id, cancellationToken));

    public async Task<UserDto> SaveAsync(Guid? id, SaveUserRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = id.HasValue
            ? await FindActiveAsync(IncludeRoles(db.Users), id.Value, cancellationToken)
            : new AppUser();
        var username = request.Username.Trim();
        if (user.Username != username)
        {
            user.TokenVersion = Guid.NewGuid();
        }
        user.Username = username;
        user.NormalizedUsername = AccountQueries.Normalize(username);
        user.Email = request.Email.Trim();
        user.NormalizedEmail = AccountQueries.Normalize(user.Email);
        user.Person = request.Person is { } reference
            ? await db.Persons.SingleOrDefaultAsync(person => person.Id == reference.Id && !person.Voided, cancellationToken)
                ?? throw new CatalogNotFoundException("Không tìm thấy hồ sơ cá nhân cần liên kết.")
            : null;
        user.PersonId = user.Person?.Id;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        if (!id.HasValue || !string.IsNullOrEmpty(request.Password))
        {
            SetPassword(user, request.Password, request.ConfirmPassword);
        }

        if (request.Roles is not null)
        {
            await ReplaceRolesAsync(user, request.Roles.Select(item => item.Id).ToHashSet(), id.HasValue, cancellationToken);
        }

        if (!id.HasValue)
        {
            db.Users.Add(user);
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AccountQueries.MapUser(user);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = await db.Users.FindAsync([id], cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy người dùng.");
        if (user.Voided) return;
        await AccountQueries.ProtectLastAdminAsync(db, id, cancellationToken);
        user.Voided = true;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<UserDto> ChangePasswordAsync(Guid authenticatedId, ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var user = await FindActiveAsync(IncludeRoles(db.Users), authenticatedId, cancellationToken);
        SetPassword(user, request.Password, request.ConfirmPassword);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return AccountQueries.MapUser(user);
    }

    private void SetPassword(AppUser user, string? password, string? confirmation)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new AccountException(AccountError.Validation, "Mật khẩu phải có ít nhất 8 ký tự.");
        if (confirmation is not null && password != confirmation)
            throw new AccountException(AccountError.Validation, "Mật khẩu xác nhận không khớp.");

        user.PasswordHash = passwords.HashPassword(user, password);
        // JWT cũ hết hiệu lực khi mật khẩu đổi, kể cả ở phiên đăng nhập khác.
        user.TokenVersion = Guid.NewGuid();
    }

    private async Task ReplaceRolesAsync(AppUser user, HashSet<Guid> roleIds, bool exists, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.Where(role => roleIds.Contains(role.Id) && !role.Voided).ToListAsync(cancellationToken);
        if (roles.Count != roleIds.Count)
            throw new AccountException(AccountError.Validation, "Một hoặc nhiều vai trò không tồn tại.");
        if (exists && roles.All(role => role.Name != HrmRoles.Admin))
            await AccountQueries.ProtectLastAdminAsync(db, user.Id, cancellationToken);

        var existingIds = user.Roles.Select(item => item.RoleId).ToHashSet();
        foreach (var item in user.Roles)
        {
            var voided = !roleIds.Contains(item.RoleId);
            if (item.Voided == voided) continue;
            item.Voided = voided;
            item.UpdatedAt = DateTimeOffset.UtcNow;
        }
        foreach (var role in roles.Where(role => !existingIds.Contains(role.Id)))
        {
            user.Roles.Add(new UserRole { UserId = user.Id, RoleId = role.Id, Role = role });
        }
    }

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
}
