using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace backend_dotnet.Contracts;

public sealed record SaveStaffRequest : PersonFields
{
    public Guid? PersonId { get; init; }
    [StringLength(255)] public string? StaffCode { get; init; }
    [JsonConverter(typeof(OptionalCalendarDateConverter))]
    public DateOnly? RecruitmentDate
    {
        get;
        init { field = value; HasRecruitmentDate = true; }
    }
    [JsonConverter(typeof(OptionalCalendarDateConverter))]
    public DateOnly? StartDate
    {
        get;
        init { field = value; HasStartDate = true; }
    }
    internal bool HasRecruitmentDate { get; private init; }
    internal bool HasStartDate { get; private init; }
    [Range(0, int.MaxValue)] public int? ApprenticeDays { get; init; }
    [Range(0, 3)] public int? EmployeeStatus { get; init; }
    [Range(0, 1)] public int? StaffPhase { get; init; }
    public bool? RequireAttendance { get; init; }
    public bool? AllowExternalIpTimekeeping { get; init; }
    public IdReference? SalaryTemplate
    {
        get;
        init { field = value; HasSalaryTemplate = true; }
    }
    internal bool HasSalaryTemplate { get; private init; }
}

// React dùng dạng phẳng của Person và các trường riêng của nhân viên.
public sealed record StaffDto : PersonDto
{
    public Guid PersonId { get; init; }
    public string StaffCode { get; init; } = "";
    public DateOnly? RecruitmentDate { get; init; }
    public DateOnly? StartDate { get; init; }
    public int? ApprenticeDays { get; init; }
    public int EmployeeStatus { get; init; }
    public int StaffPhase { get; init; }
    public bool RequireAttendance { get; init; }
    public bool AllowExternalIpTimekeeping { get; init; }
    public PayrollReference? SalaryTemplate { get; init; }
    public IReadOnlyList<PositionSummaryDto>? Positions { get; init; }
    public IReadOnlyList<LabourAgreementDto>? Agreements { get; init; }
}

public sealed record StaffSearchRequest : PersonSearchRequest
{
    public string? StaffCode { get; init; }
    public int? EmployeeStatus { get; init; }
    public int? StaffPhase { get; init; }
    public bool? RequireAttendance { get; init; }
    public bool? AllowExternalIpTimekeeping { get; init; }
    public Guid? SalaryTemplateId { get; init; }
}

public sealed record SaveLabourAgreementRequest
{
    public Guid? StaffId { get; init; }
    public IdReference? Staff { get; init; }
    [Required, StringLength(255)] public string LabourAgreementNumber { get; init; } = "";
    [Range(1, 5)] public int ContractType { get; init; }
    [Required] public DateOnly? StartDate { get; init; }
    [JsonConverter(typeof(OptionalCalendarDateConverter))] public DateOnly? EndDate { get; init; }
    [Range(1, int.MaxValue)] public int? DurationMonths { get; init; }
    [Range(typeof(decimal), "0", "24")] public decimal? WorkingHour { get; init; }
    [Range(typeof(decimal), "0", "168")] public decimal? WorkingHourWeekMin { get; init; }
    [Required, Range(typeof(decimal), "0", "99999999999999999.99")] public decimal? Salary { get; init; }
    [JsonConverter(typeof(OptionalCalendarDateConverter))] public DateOnly? SignedDate { get; init; }
    [Range(1, 4)] public int AgreementStatus { get; init; }
}

public sealed record LabourAgreementDto(Guid Id, Guid StaffId, PositionStaffDto Staff, string LabourAgreementNumber,
    int ContractType, DateOnly StartDate, DateOnly? EndDate, int? DurationMonths, decimal? WorkingHour,
    decimal? WorkingHourWeekMin, decimal? Salary, DateOnly? SignedDate, int AgreementStatus, bool Voided,
    DateTimeOffset CreateDate, DateTimeOffset ModifyDate) : AuditDto;

public sealed record LabourAgreementSearchRequest : SearchPageRequest
{
    public Guid? StaffId { get; init; }
    public string? LabourAgreementNumber { get; init; }
    public int? ContractType { get; init; }
    public int? AgreementStatus { get; init; }
    public DateOnly? FromStartDate { get; init; }
    public DateOnly? ToStartDate { get; init; }
    public DateOnly? FromEndDate { get; init; }
    public DateOnly? ToEndDate { get; init; }
    public DateOnly? FromSignedDate { get; init; }
    public DateOnly? ToSignedDate { get; init; }
}
