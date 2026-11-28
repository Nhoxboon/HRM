using System.Security.Claims;

namespace backend_dotnet.Security;

// Controller đọc danh tính đã xác thực. Service dùng ID này để giới hạn hồ sơ của Employee.
public sealed record PersonnelAccess(Guid UserId, bool CanManage)
{
    public static PersonnelAccess From(ClaimsPrincipal principal) => new(
        Guid.Parse(principal.FindFirst(JwtAuthentication.UserId)!.Value),
        principal.IsInRole(HrmRoles.Admin) || principal.IsInRole(HrmRoles.Manager) || principal.IsInRole(HrmRoles.Hr));
}
