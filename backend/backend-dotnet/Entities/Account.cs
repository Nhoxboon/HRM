namespace backend_dotnet.Entities;

// Entity: mật khẩu được lưu dưới dạng hash. UserRole là bảng nối nhiều-nhiều.
public sealed class AppUser : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Username { get; set; } = "";
    public string NormalizedUsername { get; set; } = "";
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public Guid TokenVersion { get; set; } = Guid.NewGuid();
    public Guid? PersonId { get; set; }
    public Person? Person { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset? LastLoginTime { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<UserRole> Roles { get; } = [];
}

public sealed class Role : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class UserRole : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public Guid RoleId { get; init; }
    public AppUser User { get; init; } = null!;
    public Role Role { get; init; } = null!;
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
