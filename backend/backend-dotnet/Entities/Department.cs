namespace backend_dotnet.Entities;

// Entity: một hàng trong bảng departments. ParentId là khóa ngoại tới chính bảng này.
public sealed class Department : AuditedEntity
{
    public Guid Id { get; init; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public Guid? ParentId { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<Position> Positions { get; } = [];
}
