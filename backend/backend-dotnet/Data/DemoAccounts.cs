using backend_dotnet.Entities;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

public static class DemoAccounts
{
    private static readonly (string Username, string Role, Guid PersonId)[] Accounts =
    [
        ("demo-admin", HrmRoles.Admin, PersonnelModel.DemoAdmin),
        ("demo-manager", HrmRoles.Manager, PersonnelModel.DemoManager),
        ("demo-hr", HrmRoles.Hr, PersonnelModel.DemoHr),
        ("demo-employee", HrmRoles.Employee, PersonnelModel.DemoEmployee)
    ];

    public static async Task<int> CreateAsync(IServiceProvider services, IConfiguration config, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrmDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
        var created = 0;
        foreach (var (username, roleName, personId) in Accounts)
        {
            var normalized = AccountQueries.Normalize(username);
            if (await db.Users.AnyAsync(user => user.NormalizedUsername == normalized, cancellationToken)) continue;
            var password = config[$"AuthSeed:Passwords:{username}"];
            if (string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 256)
                throw new InvalidOperationException($"Cần cấu hình mật khẩu mẫu từ 12 đến 256 ký tự cho {username}.");
            var role = await db.Roles.SingleAsync(item => item.Name == roleName && item.IsSystem && !item.Voided,
                cancellationToken);
            var user = new AppUser
            {
                Username = username, NormalizedUsername = normalized, PersonId = personId,
                Email = $"{username}@example.invalid", NormalizedEmail = AccountQueries.Normalize($"{username}@example.invalid")
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            user.Roles.Add(new UserRole { UserId = user.Id, RoleId = role.Id, Role = role });
            db.Users.Add(user);
            created++;
        }

        await db.SaveChangesAsync(cancellationToken);
        return created;
    }
}
