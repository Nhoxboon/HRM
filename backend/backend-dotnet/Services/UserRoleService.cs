using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using backend_dotnet.Security;

namespace backend_dotnet.Services;

// Service Core: một cặp UserId và RoleId có một bản ghi. Cấp lại vai trò sẽ khôi phục bản ghi đã thu hồi.
public sealed class UserRoleService(UserRoleRepository repository, HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<UserRoleDto>> SearchAsync(AccountSearchRequest request, CancellationToken cancellationToken) =>
        repository.SearchAsync(request, cancellationToken);

    public async Task<UserRoleDto> GrantAsync(AssignRoleRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty || request.RoleId == Guid.Empty)
            throw new AccountException(AccountError.Validation, "Cần cung cấp userId và roleId.");
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = await repository.FindActiveUserAsync(request.UserId, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy người dùng.");
        var role = await repository.FindActiveRoleAsync(request.RoleId, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò.");
        var assignment = await repository.FindAssignmentAsync(user.Id, role.Id, cancellationToken);
        if (assignment is null)
        {
            assignment = new UserRole { UserId = user.Id, RoleId = role.Id, User = user, Role = role };
            repository.Add(assignment);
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
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AccountQueries.MapAssignment(assignment);
    }

    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var assignment = await repository.FindForRevocationAsync(id, cancellationToken)
            ?? throw new AccountException(AccountError.NotFound, "Không tìm thấy vai trò đã gán.");
        if (assignment.Voided) return;
        if (assignment.Role.Name == HrmRoles.Admin)
            await AccountQueries.ProtectLastAdminAsync(repository, assignment.UserId, cancellationToken);
        assignment.Voided = true;
        assignment.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
