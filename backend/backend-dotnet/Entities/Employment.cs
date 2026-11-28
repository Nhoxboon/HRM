namespace backend_dotnet.Entities;

// Id vừa là khóa chính của Staff, vừa là khóa ngoại tới hồ sơ cá nhân.
public sealed class Staff : AuditedEntity
{
    public Guid Id { get; init; }
    public Person Person { get; init; } = null!;
    public string StaffCode { get; set; } = "";
    public DateOnly? RecruitmentDate { get; set; }
    public DateOnly? StartDate { get; set; }
    public int? ApprenticeDays { get; set; }
    public int EmployeeStatus { get; set; }
    public int StaffPhase { get; set; }
    public bool RequireAttendance { get; set; } = true;
    public bool AllowExternalIpTimekeeping { get; set; }
    public Guid? SalaryTemplateId { get; set; }
    public SalaryTemplate? SalaryTemplate { get; set; }
    public List<Position> Positions { get; } = [];
    public List<StaffLabourAgreement> Agreements { get; } = [];
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StaffLabourAgreement : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StaffId { get; set; }
    public Staff Staff { get; set; } = null!;
    public string LabourAgreementNumber { get; set; } = "";
    public int ContractType { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public int? DurationMonths { get; set; }
    public decimal? WorkingHour { get; set; }
    public decimal? WorkingHourWeekMin { get; set; }
    public decimal? Salary { get; set; }
    public DateOnly? SignedDate { get; set; }
    public int AgreementStatus { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
