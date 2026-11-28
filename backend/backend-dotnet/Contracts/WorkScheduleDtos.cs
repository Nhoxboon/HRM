using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using backend_dotnet.Entities;
using backend_dotnet.Services;

namespace backend_dotnet.Contracts;

public sealed record SaveWorkScheduleRequest
{
    public Guid? StaffId { get; init; }
    public IdReference? Staff { get; init; }
    public Guid? CoordinatorId { get; init; }
    public IdReference? Coordinator { get; init; }
    [JsonConverter(typeof(VietnamWorkingDateConverter))] public DateOnly? WorkingDate { get; init; }
    [JsonConverter(typeof(VietnamTimestampConverter))] public DateTimeOffset? CheckIn { get; init; }
    [JsonConverter(typeof(VietnamTimestampConverter))] public DateTimeOffset? CheckOut { get; init; }
    [Range(1, 3)] public int? ShiftWorkType { get; init; }
    [Range(1, 7)] public int? ShiftWorkStatus { get; init; }
    public bool? IsLocked { get; init; }
}

public sealed record WorkScheduleSearchRequest : SearchPageRequest
{
    public Guid? StaffId { get; init; }
    public Guid? CoordinatorId { get; init; }
    public int? ShiftWorkType { get; init; }
    public int? ShiftWorkStatus { get; init; }
    public bool? IsLocked { get; init; }
}

public sealed record AttendanceRequest(Guid? StaffId, [Range(1, 3)] int? ShiftWorkType, string? Action);
public sealed record WorkScheduleLockRequest([Required] bool? IsLocked);
public sealed record WorkingDaysDto(Guid StaffId, DateOnly FromDate, DateOnly ToDate, decimal WorkingDays);

public sealed record WorkScheduleDto(Guid Id, Guid StaffId, PositionStaffDto Staff, DateOnly WorkingDate,
    ShiftWorkType ShiftWorkType, ShiftWorkStatus ShiftWorkStatus, DateTimeOffset? CheckIn, DateTimeOffset? CheckOut,
    Guid? CoordinatorId, PositionStaffDto? Coordinator, bool IsLocked, bool Voided, decimal WorkingDays,
    DateTimeOffset CreatedAt, DateTimeOffset ModifiedAt) : AuditDto;

public sealed class VietnamWorkingDateConverter : JsonConverter<DateOnly?>
{
    private static readonly CalendarDateConverter Calendar = new();

    public override DateOnly? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && reader.GetString() is { Length: 10 })
            return Calendar.Read(ref reader, typeof(DateOnly), options);
        return VietnamTimestampConverter.ReadUtc(ref reader) is { } timestamp ? VietnamTime.Date(timestamp) : null;
    }

    public override void Write(Utf8JsonWriter writer, DateOnly? value, JsonSerializerOptions options)
    {
        if (value is { } date) Calendar.Write(writer, date, options);
        else writer.WriteNullValue();
    }
}

// Form Phân ca gửi datetime không offset. Giá trị đó thuộc giờ Việt Nam.
public sealed class VietnamTimestampConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadUtc(ref reader);

    internal static DateTimeOffset? ReadUtc(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var value = reader.GetString()!;
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (value.Length > 10 && reader.TryGetDateTime(out var parsed))
            {
                if (parsed.Kind == DateTimeKind.Unspecified)
                {
                    try { return VietnamTime.ToStorageTime(VietnamTime.FromLocal(parsed)); }
                    catch (ArgumentException) { throw new JsonException("Giờ Việt Nam không hợp lệ."); }
                }
                if (reader.TryGetDateTimeOffset(out var timestamp)) return VietnamTime.ToStorageTime(timestamp);
            }
        }
        throw new JsonException("Thời điểm chấm công phải có định dạng ISO ngày và giờ.");
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value is { } timestamp) writer.WriteStringValue(VietnamTime.Local(timestamp));
        else writer.WriteNullValue();
    }
}
