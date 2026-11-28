using System.ComponentModel.DataAnnotations;

namespace backend_dotnet.Contracts;

// DTO: login nhận mật khẩu, còn mọi response quản trị dùng kiểu riêng không có trường mật khẩu.
public sealed record LoginRequest([Required, StringLength(255)] string Username,
    [Required, StringLength(256)] string Password);

public sealed record AuthResponse(string? Token, string Type, Guid Id, Guid? StaffId,
    string Username, string Email, IReadOnlyList<string> Roles);

public sealed record IdReference(Guid Id);

public sealed class SaveUserRequest
{
    [Required, StringLength(100)]
    public string Username { get; init; } = "";
    [Required, EmailAddress, StringLength(255)]
    public string Email { get; init; } = "";
    [StringLength(256)]
    public string? Password { get; init; }
    [StringLength(256)]
    public string? ConfirmPassword { get; init; }
    public IReadOnlyList<IdReference>? Roles { get; init; }
    public IdReference? Person { get; init; }
}

public sealed record ChangePasswordRequest([Required, StringLength(256)] string Password,
    [Required, StringLength(256)] string ConfirmPassword);

public sealed record SaveRoleRequest([Required, StringLength(100)] string Name,
    [StringLength(255)] string? Description);

public sealed record AssignRoleRequest(Guid UserId, Guid RoleId);

public sealed record RoleDto(Guid Id, string Name, string? Description, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt, bool Voided) : AuditDto;

public sealed record UserDto(Guid Id, string Username, string Email, IReadOnlyList<RoleDto> Roles,
    DateTimeOffset? LastLoginTime, bool Voided, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    PersonSummaryDto? Person = null) : AuditDto;

public sealed record UserSummaryDto(Guid Id, string Username);

public sealed record UserRoleDto(Guid Id, Guid UserId, Guid RoleId, UserSummaryDto User, RoleDto Role,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;

public sealed record AccountSearchRequest : SearchPageRequest
{
    public Guid? UserId { get; init; }
    public Guid? RoleId { get; init; }
    public string? Username { get; init; }
    public string? Email { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
}
