using backend_dotnet.Entities;

namespace backend_dotnet.Services;

internal static class ShiftRules
{
    public const string Present = "present";
    public const string Late = "late";
    public const string Absent = "absent";
    public const string Leave = "leave";
    public const string Pending = "pending";

    public const int MorningStartMinutes = 8 * 60 + 30;
    public const int AfternoonStartMinutes = 13 * 60 + 30;

    public static int StartMinutes(ShiftWorkType shift) =>
        shift == ShiftWorkType.Afternoon ? AfternoonStartMinutes : MorningStartMinutes;

    public static bool Covers(ShiftWorkType shift, DateTimeOffset checkIn, DateTimeOffset checkOut)
    {
        var start = VietnamTime.Local(checkIn);
        var end = VietnamTime.Local(checkOut);
        var startMinute = start.Hour * 60 + start.Minute;
        var endMinute = end.Hour * 60 + end.Minute;
        var scheduledEnd = shift switch
        {
            ShiftWorkType.Morning => 12 * 60,
            _ => 17 * 60 + 30
        };
        return startMinute <= StartMinutes(shift) && endMinute >= scheduledEnd;
    }

    public static ShiftWorkType? CompletedShift(DateTimeOffset checkIn, DateTimeOffset checkOut)
    {
        if (Covers(ShiftWorkType.FullDay, checkIn, checkOut)) return ShiftWorkType.FullDay;
        if (Covers(ShiftWorkType.Morning, checkIn, checkOut)) return ShiftWorkType.Morning;
        if (Covers(ShiftWorkType.Afternoon, checkIn, checkOut)) return ShiftWorkType.Afternoon;
        return null;
    }
}
