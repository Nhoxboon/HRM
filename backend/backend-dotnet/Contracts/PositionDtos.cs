using System.ComponentModel.DataAnnotations;

namespace backend_dotnet.Contracts;

public sealed record SavePositionRequest(
    [Required, StringLength(255)] string Name,
    [StringLength(255)] string? Code,
    [StringLength(255)] string? Description,
    Guid? DepartmentId,
    bool IsMain,
    Guid? StaffId,
    IdReference? Department,
    IdReference? Staff);

public sealed record PositionSearchRequest : SearchPageRequest
{
    public Guid? DepartmentId { get; init; }
    public Guid? StaffId { get; init; }
    public bool? IsMain { get; init; }
    public string? Code { get; init; }
    public string? Name { get; init; }
}

public sealed record PositionSummaryDto(Guid Id, string Code, string Name, string? Description, bool IsMain);

public sealed record PositionStaffDto(Guid Id, string StaffCode, string DisplayName);

public sealed record PositionDto(Guid Id, string Code, string Name, string? Description,
    bool IsMain, Guid? DepartmentId, DepartmentDto? Department, bool Voided,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid? StaffId = null, PositionStaffDto? Staff = null) : AuditDto;
