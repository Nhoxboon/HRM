using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace backend_dotnet.Contracts;

// React gửi ISO có giờ. PostgreSQL lưu ngày sinh và ngày cấp giấy tờ dưới dạng date.
public sealed class CalendarDateConverter : JsonConverter<DateOnly>
{
    public override DateOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            if (DateOnly.TryParseExact(reader.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date)) return date;
            if (reader.TryGetDateTimeOffset(out var timestamp)) return DateOnly.FromDateTime(timestamp.DateTime);
        }
        throw new JsonException("Ngày phải có định dạng ISO.");
    }

    public override void Write(Utf8JsonWriter writer, DateOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
}

// Input date trống từ form React tương đương không có ngày.
public sealed class OptionalCalendarDateConverter : JsonConverter<DateOnly?>
{
    private static readonly CalendarDateConverter Calendar = new();

    public override DateOnly? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && string.IsNullOrWhiteSpace(reader.GetString())
            ? null : Calendar.Read(ref reader, typeof(DateOnly), options);

    public override void Write(Utf8JsonWriter writer, DateOnly? value, JsonSerializerOptions options)
    {
        if (value is { } date) Calendar.Write(writer, date, options);
        else writer.WriteNullValue();
    }
}
