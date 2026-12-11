using backend_dotnet.Data;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class DashboardRepository(HrmDbContext db)
{
    public Task<long> CountUsersAsync(DateTimeOffset monthEnd, CancellationToken token) =>
        db.Users.LongCountAsync(item => !item.Voided && item.CreatedAt <= monthEnd, token);

    public Task<long> CountDepartmentsAsync(DateTimeOffset monthEnd, CancellationToken token) =>
        db.Departments.LongCountAsync(item => !item.Voided && item.CreatedAt <= monthEnd, token);

    public Task<long> CountSalaryTemplatesAsync(DateTimeOffset monthEnd, CancellationToken token) =>
        db.SalaryTemplates.LongCountAsync(item => !item.Voided && item.CreatedAt <= monthEnd, token);

    public Task<long> CountStaffAsync(DateTimeOffset monthEnd, CancellationToken token) =>
        db.Staff.LongCountAsync(item => !item.Voided && !item.Person.Voided &&
            item.CreatedAt <= monthEnd, token);

    public Task<long> CountRecruitmentRequestsAsync(CancellationToken token) =>
        db.RecruitmentRequests.LongCountAsync(token);

    public Task<long> CountCompletedSchedulesAsync(DateOnly first, DateOnly last, CancellationToken token) =>
        WorkScheduleRepository.CompletedSchedules(db, first, last).LongCountAsync(token);
}
