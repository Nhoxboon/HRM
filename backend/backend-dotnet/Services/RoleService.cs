using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

// Service Core: các tên vai trò hệ thống là một phần của policy. Chỉ phần mô tả của chúng có thể sửa.
public sealed class RoleService(RoleRepository repository, HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<RoleDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        repository.SearchAsync(request, cancellationToken);

    public async Task<IReadOnlyList<RoleDto>> ExportAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        (await repository.SearchAllAsync(request, cancellationToken)).Select(AccountQueries.MapRole).ToArray();

    public async Task<IReadOnlyList<RoleDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await repository.GetAllActiveAsync(cancellationToken)).Select(AccountQueries.MapRole).ToArray();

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
        if (!id.HasValue) repository.Add(role);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return AccountQueries.MapRole(role);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await repository.FindForDeleteAsync(id, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò.");
        if (role.IsSystem)
            throw new AccountException(AccountError.Validation, "Vai trò hệ thống không thể xóa.");
        if (role.Voided) return;
        role.Voided = true;
        role.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Role> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.FindActiveAsync(id, cancellationToken)
        ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò.");
}
