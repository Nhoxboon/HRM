namespace backend_dotnet.Entities;

// DepartmentId có thể rỗng. Khi có phòng ban, PostgreSQL kiểm tra khóa ngoại.
public sealed class Position : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public Guid? StaffId { get; set; }
    public Staff? Staff { get; set; }
    public bool IsMain { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
