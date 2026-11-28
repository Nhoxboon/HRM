namespace backend_dotnet.Entities;

public enum ShiftWorkType
{
    Morning = 1,
    Afternoon = 2,
    FullDay = 3
}

public enum ShiftWorkStatus
{
    Created = 1,
    CheckedIn = 2,
    InsufficientHours = 3,
    WorkedFullHours = 4,
    Absent = 5,
    NotYetDue = 6,
    OnLeave = 7
}

public sealed class StaffWorkSchedule : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StaffId { get; set; }
    public Staff Staff { get; set; } = null!;
    public Guid? CoordinatorId { get; set; }
    public Staff? Coordinator { get; set; }
    public DateOnly WorkingDate { get; set; }
    public ShiftWorkType ShiftWorkType { get; set; } = ShiftWorkType.FullDay;
    public ShiftWorkStatus ShiftWorkStatus { get; set; } = ShiftWorkStatus.Created;
    public DateTimeOffset? CheckIn { get; set; }
    public DateTimeOffset? CheckOut { get; set; }
    public string? AttendanceNote { get; set; }
    public bool IsLocked { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
