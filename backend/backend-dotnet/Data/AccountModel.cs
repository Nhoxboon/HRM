using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

internal static class AccountModel
{
    public static void Configure(ModelBuilder model)
    {
        var users = model.Entity<AppUser>();
        users.ToTable("users");
        users.Property(user => user.Username).HasMaxLength(100);
        users.Property(user => user.NormalizedUsername).HasMaxLength(100);
        users.Property(user => user.Email).HasMaxLength(255);
        users.Property(user => user.NormalizedEmail).HasMaxLength(255);
        users.Property(user => user.TokenVersion).IsConcurrencyToken();
        users.HasIndex(user => user.NormalizedUsername).IsUnique().HasDatabaseName("ux_users_username");
        users.HasIndex(user => user.NormalizedEmail).IsUnique().HasDatabaseName("ux_users_email");

        var roles = model.Entity<Role>();
        roles.ToTable("roles");
        roles.Property(role => role.Name).HasMaxLength(100);
        roles.Property(role => role.NormalizedName).HasMaxLength(100);
        roles.Property(role => role.Description).HasMaxLength(255);
        roles.HasIndex(role => role.NormalizedName).IsUnique().HasDatabaseName("ux_roles_name");

        var assignments = model.Entity<UserRole>();
        assignments.ToTable("user_roles");
        assignments.HasOne(item => item.User).WithMany(user => user.Roles).HasForeignKey(item => item.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        assignments.HasOne(item => item.Role).WithMany().HasForeignKey(item => item.RoleId)
            .OnDelete(DeleteBehavior.Restrict);
        assignments.HasIndex(item => new { item.UserId, item.RoleId }).IsUnique()
            .HasDatabaseName("ux_user_roles_pair");

        // Migration tạo bốn vai trò với ID cố định. Tài khoản mẫu được tạo bằng lệnh riêng.
        var timestamp = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Role SystemRole(string id, string name, string description) => new()
        {
            Id = Guid.Parse(id), Name = name, NormalizedName = name, Description = description,
            IsSystem = true, CreatedAt = timestamp, UpdatedAt = timestamp
        };
        roles.HasData(
            SystemRole("81bfb18a-5aea-490d-9292-e4cd756445e1", HrmRoles.Admin, "Quản trị hệ thống"),
            SystemRole("81bfb18a-5aea-490d-9292-e4cd756445e2", HrmRoles.Manager, "Quản lý"),
            SystemRole("81bfb18a-5aea-490d-9292-e4cd756445e3", HrmRoles.Hr, "Nhân sự"),
            SystemRole("81bfb18a-5aea-490d-9292-e4cd756445e4", HrmRoles.Employee, "Nhân viên"));
    }
}
