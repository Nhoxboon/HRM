using System.ComponentModel.DataAnnotations;
using backend_dotnet.Entities;

namespace backend_dotnet.Contracts;

public sealed record PayrollReference(Guid Id, string Name);
public sealed record SalaryTemplateDto(Guid Id, string Code, string Name, string? Description, bool Voided,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;
public sealed record SalaryTemplateItemDto(Guid Id, Guid SalaryTemplateId, PayrollReference SalaryTemplate,
    string Code, string Name, int DisplayOrder, SalaryItemType SalaryItemType, decimal? DefaultAmount,
    string? Formula, bool Voided, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;
public sealed record SalaryPeriodDto(Guid Id, string Code, string Name, string? Description,
    DateOnly StartDate, DateOnly EndDate, SalaryPeriodStatus SalaryPeriodStatus, decimal? EstimatedWorkingDays,
    bool Voided, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;
public sealed record SalaryResultDto(Guid Id, Guid SalaryPeriodId, PayrollReference SalaryPeriod, Guid SalaryTemplateId,
    PayrollReference SalaryTemplate, string Name, bool Voided, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;
public sealed record SalaryResultItemReference(Guid Id, PayrollReference SalaryResult, PositionStaffDto Staff);
public sealed record SalaryLineReference(Guid Id, string Code, string Name, int DisplayOrder);
public sealed record SalaryResultDetailDto(Guid Id, Guid SalaryResultItemId, SalaryResultItemReference SalaryResultItem,
    Guid SalaryTemplateItemId, SalaryLineReference SalaryTemplateItem, decimal Value, bool Voided,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;
public sealed record SalaryResultItemDto(Guid Id, Guid SalaryResultId, PayrollReference SalaryResult, Guid StaffId,
    PositionStaffDto Staff, IReadOnlyList<SalaryResultDetailDto> SalaryResultItemDetails, decimal TotalAmount,
    bool Voided, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;

public sealed record PayrollSearchRequest : SearchPageRequest
{
    public string? Code { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public Guid? SalaryTemplateId { get; init; }
    public SalaryItemType? SalaryItemType { get; init; }
    public SalaryPeriodStatus? SalaryPeriodStatus { get; init; }
    public DateOnly? StartDateFrom { get; init; }
    public DateOnly? StartDateTo { get; init; }
    public DateOnly? EndDateFrom { get; init; }
    public DateOnly? EndDateTo { get; init; }
    public Guid? SalaryPeriodId { get; init; }
    public Guid? SalaryResultId { get; init; }
    public Guid? StaffId { get; init; }
    public string? StaffCode { get; init; }
    public string? StaffName { get; init; }
    public Guid? SalaryResultItemId { get; init; }
    public Guid? SalaryTemplateItemId { get; init; }
    public decimal? MinValue { get; init; }
    public decimal? MaxValue { get; init; }
}

public sealed record SaveSalaryTemplateRequest(
    [Required, StringLength(100)] string Code,
    [Required, StringLength(255)] string Name,
    [StringLength(2000)] string? Description);
public sealed record SaveSalaryTemplateItemRequest(
    [Required] Guid? SalaryTemplateId,
    [Required, StringLength(100)] string Code,
    [Required, StringLength(255)] string Name,
    [Range(0, int.MaxValue)] int DisplayOrder,
    [Range(1, 3)] int SalaryItemType,
    decimal? DefaultAmount,
    [StringLength(512)] string? Formula);
public sealed record SaveSalaryPeriodRequest(
    [Required, StringLength(100)] string Code,
    [Required, StringLength(255)] string Name,
    [StringLength(2000)] string? Description,
    [Required] DateOnly? StartDate,
    [Required] DateOnly? EndDate,
    [Range(1, 3)] int SalaryPeriodStatus = 1,
    [Range(typeof(decimal), "0", "99999.99")] decimal? EstimatedWorkingDays = null);
public sealed record SaveSalaryResultRequest(
    [Required, StringLength(255)] string Name, Guid? SalaryPeriodId, Guid? SalaryTemplateId,
    IdReference? SalaryPeriod, IdReference? SalaryTemplate);
public sealed record SaveSalaryResultItemRequest(Guid? SalaryResultId, Guid? StaffId,
    IdReference? SalaryResult, IdReference? Staff);
public sealed record SaveSalaryResultDetailRequest(Guid? SalaryResultItemId, Guid? SalaryTemplateItemId,
    IdReference? SalaryResultItem, IdReference? SalaryTemplateItem, [Required] decimal? Value);

public sealed record CalculateSalaryRequest([Required] Guid? SalaryPeriodId, Guid? StaffId,
    Guid? SalaryResultId, bool AllStaff = false);
public sealed record CalculatedSalaryLineDto(Guid SalaryTemplateItemId, string Code, string Name,
    SalaryItemType SalaryItemType, decimal Value, int DisplayOrder);
public sealed record CalculateSalaryResponse(Guid SalaryResultId, Guid SalaryResultItemId, Guid StaffId,
    string StaffCode, string StaffName, Guid SalaryPeriodId, string SalaryPeriodName, decimal TotalSalary,
    IReadOnlyList<CalculatedSalaryLineDto> Items);
public sealed record SendSalaryEmailRequest([Required] Guid? SalaryPeriodId, Guid? StaffId, bool IsAllStaff);
