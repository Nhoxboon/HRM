using System.ComponentModel.DataAnnotations;

namespace backend_dotnet.Contracts;

// DTO: đây là dữ liệu client được gửi, tách khỏi các trường do backend quản lý trong Entity.
public sealed record SaveDepartmentRequest(
    [Required, StringLength(255)] string Name,
    [StringLength(255)] string? Code,
    [StringLength(255)] string? Description,
    Guid? ParentId);

public sealed record DepartmentDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    Guid? ParentId,
    bool Voided,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DepartmentDto? Parent = null,
    IReadOnlyList<DepartmentDto>? SubRows = null,
    IReadOnlyList<PositionSummaryDto>? Positions = null) : AuditDto;

public sealed record DepartmentSearchRequest
{
    public Guid? Id { get; init; }
    public Guid? ParentId { get; init; }
    public int? PageIndex { get; init; }
    public int? PageSize { get; init; }
    public string? Keyword { get; init; }
    public string? Code { get; init; }
    public string? Name { get; init; }
    public bool? Voided { get; init; }
    public DateTimeOffset? FromDate { get; init; }
    public DateTimeOffset? ToDate { get; init; }
    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }
    public bool? OrderBy { get; init; }
}
