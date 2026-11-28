using System.Globalization;
using System.Text.RegularExpressions;
using Cronos;

namespace backend_dotnet.Services;

internal static class AttendanceAbsenceSchedule
{
    public const string ConfigKey = "ATTENDANCE_ABSENT_CRON";
    public const string DefaultCron = "0 0 0 * * ?";
    private static readonly Regex FriendlyTime = new(@"^([0-9]{1,2})[hH:]?([0-9]{2})?$",
        RegexOptions.CultureInvariant);

    public static CronExpression Parse(string? value)
    {
        var text = string.IsNullOrWhiteSpace(value) ? DefaultCron : value.Trim();
        var match = FriendlyTime.Match(text);
        if (match.Success)
        {
            var hour = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var minute = match.Groups[2].Success
                ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
            text = FormattableString.Invariant($"0 {minute} {hour} * * ?");
        }

        return CronExpression.Parse(text, CronFormat.IncludeSeconds);
    }
}
