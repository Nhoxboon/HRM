namespace backend_dotnet.Entities;

// ConfigKey là khóa nghiệp vụ. ConfigValue lưu dạng chuỗi.
public sealed class SystemConfig : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string ConfigKey { get; set; }
    public string? ConfigValue { get; set; }
    public int? NumberOfZero { get; set; }
    public string? Note { get; set; }
    public int? ConfigType { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
