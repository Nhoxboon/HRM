using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class SalaryNotificationRepository(HrmDbContext db)
{
    public Task<SalaryPeriod> GetPeriodAsync(Guid periodId, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryPeriods.AsNoTracking(), periodId, "kỳ lương", token);

    public void Enqueue(SalaryEmailOutbox message) =>
        db.SalaryEmailOutbox.Add(message);

    public Task<SalaryResultItem[]> ListResultsAsync(Guid periodId, Guid? staffId, CancellationToken token)
    {
        var query = db.SalaryResultItems.AsNoTracking().Where(item => !item.Voided && !item.SalaryResult.Voided &&
            item.SalaryResult.SalaryPeriodId == periodId && !item.SalaryResult.SalaryTemplate.Voided &&
            !item.Staff.Voided && !item.Staff.Person.Voided && item.Details.Any(detail => !detail.Voided));
        if (staffId is Guid id) query = query.Where(item => item.StaffId == id);
        return query.Include(item => item.SalaryResult)
            .Include(item => item.Staff).ThenInclude(item => item.Person)
            .Include(item => item.Details.Where(detail => !detail.Voided)).ToArrayAsync(token);
    }
}
