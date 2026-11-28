using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

internal static class AccountQueries
{
    public static string Normalize(string value) => value.Trim().ToUpperInvariant();

    public static RoleDto MapRole(Role role) =>
        new(role.Id, role.Name, role.Description, role.CreatedAt, role.UpdatedAt, role.Voided)
        { CreatedBy = role.CreatedBy, UpdatedBy = role.UpdatedBy };

    public static UserDto MapUser(AppUser user) =>
        new(user.Id, user.Username, user.Email,
            user.Roles.Where(item => !item.Voided && !item.Role.Voided)
                .OrderBy(item => item.Role.Name).Select(item => MapRole(item.Role)).ToArray(),
            user.LastLoginTime, user.Voided, user.CreatedAt, user.UpdatedAt,
            user.Person is { Voided: false } person ? new PersonSummaryDto(person.Id, person.DisplayName) : null)
        { CreatedBy = user.CreatedBy, UpdatedBy = user.UpdatedBy };

    public static UserRoleDto MapAssignment(UserRole item) => new(item.Id, item.UserId, item.RoleId,
        new UserSummaryDto(item.UserId, item.User.Username), MapRole(item.Role), item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };

    public static async Task ProtectLastAdminAsync(HrmDbContext db, Guid userId, CancellationToken cancellationToken)
    {
        var admins = db.UserRoles.Where(item =>
            !item.Voided && !item.User.Voided && !item.Role.Voided && item.Role.Name == HrmRoles.Admin);
        if (await admins.AnyAsync(item => item.UserId == userId, cancellationToken) &&
            !await admins.AnyAsync(item => item.UserId != userId, cancellationToken))
        {
            throw new AccountException(AccountError.Validation, "Cần giữ ít nhất một tài khoản Admin đang hoạt động.");
        }
    }
}
