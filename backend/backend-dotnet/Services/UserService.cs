using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using backend_dotnet.Security;
using Microsoft.AspNetCore.Identity;

namespace backend_dotnet.Services;

// Service Core: quản lý tài khoản và cập nhật danh sách vai trò trong cùng transaction.
public sealed class UserService(UserRepository repository, UserRoleRepository userRoles, HrmUnitOfWork unitOfWork,
    IPasswordHasher<AppUser> passwords)
{
    public Task<PageResponse<UserDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        repository.SearchAsync(request, cancellationToken);

    public async Task<IReadOnlyList<UserDto>> ExportAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        (await repository.SearchAllAsync(request, cancellationToken)).Select(AccountQueries.MapUser).ToArray();

    public async Task<IReadOnlyList<UserDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await repository.GetAllActiveAsync(cancellationToken)).Select(AccountQueries.MapUser).ToArray();

    public async Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        AccountQueries.MapUser(await repository.GetByIdAsync(id, cancellationToken));

    public async Task<UserDto> SaveAsync(Guid? id, SaveUserRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = id.HasValue
            ? await repository.GetForUpdateAsync(id.Value, cancellationToken)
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
            ? await repository.FindActivePersonAsync(reference.Id, cancellationToken)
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
            repository.Add(user);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AccountQueries.MapUser(user);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = await repository.FindForDeleteAsync(id, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy người dùng.");
        if (user.Voided) return;
        await AccountQueries.ProtectLastAdminAsync(userRoles, id, cancellationToken);
        user.Voided = true;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<UserDto> ChangePasswordAsync(Guid authenticatedId, ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var user = await repository.GetForUpdateAsync(authenticatedId, cancellationToken);
        SetPassword(user, request.Password, request.ConfirmPassword);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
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
        var roles = await repository.FindActiveRolesAsync(roleIds, cancellationToken);
        if (roles.Count != roleIds.Count)
            throw new AccountException(AccountError.Validation, "Một hoặc nhiều vai trò không tồn tại.");
        if (exists && roles.All(role => role.Name != HrmRoles.Admin))
            await AccountQueries.ProtectLastAdminAsync(userRoles, user.Id, cancellationToken);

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
}
