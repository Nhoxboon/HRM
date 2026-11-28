using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace backend_dotnet.Contracts;

public sealed record TimekeepingSearchRequest : SearchPageRequest
{
    public string Period { get; init; } = "today";
    public string? Status { get; init; }
}

public sealed record TimekeepingUpdateRequest
{
    [Required] public string Status { get; init; } = "";
    [Required] public DateTimeOffset? ModifiedAt { get; init; }
    [JsonConverter(typeof(VietnamTimestampConverter))] public DateTimeOffset? CheckIn { get; init; }
    [JsonConverter(typeof(VietnamTimestampConverter))] public DateTimeOffset? CheckOut { get; init; }
    [StringLength(500)] public string? Note { get; init; }
}

public sealed record TimekeepingRowDto(Guid Id, PositionStaffDto Staff, DateOnly WorkingDate,
    DateTimeOffset? CheckIn, DateTimeOffset? CheckOut, string Status, string? Note, bool IsLocked,
    DateTimeOffset ModifiedAt) : AuditDto;
public sealed record TimekeepingSummaryDto(long Present, long Late, long Absent);
public sealed record TimekeepingPageDto(PageResponse<TimekeepingRowDto> Page, TimekeepingSummaryDto Summary);
