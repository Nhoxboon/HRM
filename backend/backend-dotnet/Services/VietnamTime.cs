namespace backend_dotnet.Services;

internal static class VietnamTime
{
    public const string ZoneId = "Asia/Ho_Chi_Minh";
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    public static DateTimeOffset Local(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Zone);
    public static DateOnly Date(DateTimeOffset value) => DateOnly.FromDateTime(Local(value).DateTime);

    public static DateTimeOffset FromLocal(DateTime value) =>
        new(TimeZoneInfo.ConvertTimeToUtc(value, Zone));

    // PostgreSQL có độ phân giải microsecond. Làm tròn xuống trước khi ghi và trả kết quả.
    public static DateTimeOffset ToStorageTime(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % 10));
    }
}
