using System.Data;
using System.Globalization;
using backend_dotnet.Contracts;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

public sealed class DashboardService(DashboardRepository repository, HrmUnitOfWork unitOfWork, TimeProvider time)
{
    public async Task<DashboardStatsDto> GetStatsAsync(string? monthKey, CancellationToken token)
    {
        var first = StartOfMonth(monthKey);
        var last = new DateOnly(first.Year, first.Month, DateTime.DaysInMonth(first.Year, first.Month));
        var monthEnd = VietnamTime.FromLocal(last.ToDateTime(TimeOnly.MaxValue));

        // Tất cả thẻ thống kê đọc cùng một ảnh dữ liệu PostgreSQL trong request.
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var users = await repository.CountUsersAsync(monthEnd, token);
        var departments = await repository.CountDepartmentsAsync(monthEnd, token);
        var templates = await repository.CountSalaryTemplatesAsync(monthEnd, token);
        var employees = await repository.CountStaffAsync(monthEnd, token);
        // Đồng bộ theo Java, đếm toàn bộ yêu cầu tuyển dụng, kể cả bản ghi đã xóa mềm.
        var recruitmentRequestCount = await repository.CountRecruitmentRequestsAsync(token);
        var completed = await repository.CountCompletedSchedulesAsync(first, last, token);
        await transaction.CommitAsync(token);

        return new(first.ToString("MM-yyyy", CultureInfo.InvariantCulture), new(users),
            new(departments, templates), new(employees, recruitmentRequestCount, completed));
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
