using Cronos;
using Microsoft.Extensions.Options;

namespace backend_dotnet.Services;

public sealed class AttendanceAbsenceOptions
{
    public bool Enabled { get; init; } = true;
}

public sealed class AttendanceAbsenceWorker(IServiceScopeFactory scopes, TimeProvider time,
    IOptions<AttendanceAbsenceOptions> options, ILogger<AttendanceAbsenceWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;

        var configured = false;
        string? currentValue = null;
        CronExpression? schedule = null;
        DateTimeOffset? nextRun = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = RefreshInterval;
            try
            {
                // HostedService sống cùng process, còn DbContext được tạo và hủy trong scope từng lượt.
                await using var scope = scopes.CreateAsyncScope();
                var configs = scope.ServiceProvider.GetRequiredService<SystemConfigService>();
                var value = await configs.GetActiveValueAsync(AttendanceAbsenceSchedule.ConfigKey, stoppingToken);
                if (!configured || value != currentValue)
                {
                    configured = true;
                    currentValue = value;
                    (schedule, nextRun) = ReadSchedule(value);
                }

                if (schedule is not null && nextRun is { } scheduledAt && scheduledAt <= time.GetUtcNow())
                {
                    var date = VietnamTime.Date(scheduledAt).AddDays(-1);
                    var schedules = scope.ServiceProvider.GetRequiredService<WorkScheduleService>();
                    var count = await schedules.MarkAbsentAsync(date, stoppingToken);
                    logger.LogInformation("Đã đánh dấu vắng {Count} ca của ngày {WorkingDate:yyyy-MM-dd}.", count, date);
                    nextRun = schedule.GetNextOccurrence(time.GetUtcNow(), VietnamTime.Zone);
                }

                if (nextRun is { } next)
                {
                    var remaining = next - time.GetUtcNow();
                    delay = remaining <= TimeSpan.Zero ? TimeSpan.Zero :
                        remaining < RefreshInterval ? remaining : RefreshInterval;
                }
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(error, "Chưa xử lý được tác vụ đánh dấu vắng. Sẽ thử lại.");
                delay = RetryInterval;
            }

            await Task.Delay(delay, time, stoppingToken);
        }
    }

    private (CronExpression? Schedule, DateTimeOffset? NextRun) ReadSchedule(string? value)
    {
        try
        {
            var schedule = AttendanceAbsenceSchedule.Parse(value);
            var next = schedule.GetNextOccurrence(time.GetUtcNow(), VietnamTime.Zone);
            logger.LogInformation("Lịch đánh dấu vắng theo giờ Việt Nam. Lượt tiếp theo: {NextRun}.",
                next is { } date ? VietnamTime.Local(date) : null);
            return (schedule, next);
        }
        catch (CronFormatException)
        {
            // Dữ liệu được nhập trực tiếp có thể bỏ qua validation của API cấu hình.
            logger.LogWarning("Tạm dừng tác vụ đánh dấu vắng vì {ConfigKey} không hợp lệ.", AttendanceAbsenceSchedule.ConfigKey);
            return (null, null);
        }
    }
}
