using System.Data;
using System.Globalization;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class DashboardService(HrmDbContext db, TimeProvider time)
{
    public async Task<DashboardStatsDto> GetStatsAsync(string? monthKey, CancellationToken token)
    {
        var first = StartOfMonth(monthKey);
        var last = new DateOnly(first.Year, first.Month, DateTime.DaysInMonth(first.Year, first.Month));
        var monthEnd = VietnamTime.FromLocal(last.ToDateTime(TimeOnly.MaxValue));

        // Tất cả thẻ thống kê đọc cùng một ảnh dữ liệu PostgreSQL trong request.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var users = await db.Users.LongCountAsync(item => !item.Voided && item.CreatedAt <= monthEnd, token);
        var departments = await db.Departments.LongCountAsync(item => !item.Voided && item.CreatedAt <= monthEnd, token);
        var templates = await db.SalaryTemplates.LongCountAsync(item => !item.Voided && item.CreatedAt <= monthEnd, token);
        var employees = await db.Staff.LongCountAsync(item => !item.Voided && !item.Person.Voided &&
            item.CreatedAt <= monthEnd, token);
        var recruitingPositions = await db.RecruitmentRequests.Where(item => !item.Voided && !item.Position.Voided &&
                item.CreatedAt <= monthEnd && item.ProposalDate <= last)
            .Select(item => item.PositionId).Distinct().LongCountAsync(token);
        var completed = await WorkScheduleService.CompletedSchedules(db, first, last).LongCountAsync(token);
        await transaction.CommitAsync(token);

        return new(first.ToString("MM-yyyy", CultureInfo.InvariantCulture), new(users),
            new(departments, templates), new(employees, recruitingPositions, completed));
    }

    public async Task<DashboardSyncDto> RefreshAsync(string? monthKey, CancellationToken token)
    {
        var stats = await GetStatsAsync(monthKey, token);
        return new(stats.Id, new(stats.AdminStats.TotalUsers),
            new(stats.ManagerStats.TotalDepartments, stats.ManagerStats.TotalSalaryTemplates),
            new(stats.HrStats.TotalEmployees, stats.HrStats.OpenPositions, stats.HrStats.CompletedAttendance),
            "Đồng bộ thành công!");
    }

    private DateOnly StartOfMonth(string? monthKey)
    {
        if (monthKey is null)
        {
            var today = VietnamTime.Date(time.GetUtcNow());
            return new DateOnly(today.Year, today.Month, 1);
        }
        if (monthKey.Length == 7 && DateOnly.TryParseExact($"01-{monthKey}", "dd-MM-yyyy",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        throw new PersonnelValidationException("Tháng phải có định dạng MM-yyyy.");
    }
}
