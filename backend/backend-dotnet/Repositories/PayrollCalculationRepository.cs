using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

internal sealed record WorkedShift(Guid StaffId, DateOnly Date, decimal Days);

public sealed class PayrollCalculationRepository(HrmDbContext db)
{
    public Task<SalaryPeriod> GetPeriodForUpdateAsync(Guid periodId, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryPeriods, periodId, "kỳ lương", token);

    public Task<Staff?> FindActiveStaffAsync(Guid id, CancellationToken token) =>
        ActiveStaff().SingleOrDefaultAsync(item => item.Id == id, token);

    public Task<Staff[]> ListStaffWithTemplatesAsync(CancellationToken token) =>
        ActiveStaff().Where(item => item.SalaryTemplate != null && !item.SalaryTemplate.Voided)
            .OrderBy(item => item.StaffCode).ThenBy(item => item.Id).ToArrayAsync(token);

    public Task<SalaryResult> GetRequestedResultAsync(Guid periodId, Guid requestedId, CancellationToken token) =>
        PayrollQueries.RequireAsync(ExistingResults(periodId), requestedId, "bảng lương của kỳ", token);

    public Task<List<SalaryTemplateItem>> ListTemplateItemsAsync(Guid[] templateIds, CancellationToken token) =>
        db.SalaryTemplateItems.AsNoTracking()
            .Where(item => templateIds.Contains(item.SalaryTemplateId) && !item.Voided).ToListAsync(token);

    public Task<Dictionary<Guid, SalaryResult>> FindResultsByTemplateAsync(Guid periodId, Guid[] templateIds,
        CancellationToken token) =>
        ExistingResults(periodId).Where(item => templateIds.Contains(item.SalaryTemplateId))
            .ToDictionaryAsync(item => item.SalaryTemplateId, token);

    public Task<List<SalaryResultItem>> ListSavedItemsAsync(Guid[] staffIds, Guid periodId, CancellationToken token) =>
        db.SalaryResultItems
            .Where(item => staffIds.Contains(item.StaffId) && !item.Voided && !item.SalaryResult.Voided &&
                item.SalaryResult.SalaryPeriodId == periodId)
            .Include(item => item.SalaryResult).Include(item => item.Details.Where(detail => !detail.Voided))
            .ToListAsync(token);

    internal Task<List<WorkedShift>> ListWorkedShiftsAsync(DateOnly start, DateOnly end, Guid[] staffIds,
        CancellationToken token) =>
        WorkScheduleRepository.CompletedSchedules(db, start, end)
            .Where(item => staffIds.Contains(item.StaffId))
            .Select(item => new WorkedShift(item.StaffId, item.WorkingDate, item.ShiftWorkType == ShiftWorkType.FullDay ? 1m : 0.5m))
            .ToListAsync(token);

    public Task<List<StaffLabourAgreement>> ListAgreementsAsync(Guid[] staffIds, DateOnly start, DateOnly end,
        CancellationToken token) =>
        db.LabourAgreements.AsNoTracking()
            .Where(item => staffIds.Contains(item.StaffId) && !item.Voided && item.Salary != null &&
                (item.AgreementStatus == 2 || ((item.AgreementStatus == 3 || item.AgreementStatus == 4) && item.EndDate != null)) &&
                item.StartDate <= end && (item.EndDate == null || item.EndDate >= start))
            .OrderByDescending(item => item.StartDate).ThenByDescending(item => item.SignedDate.HasValue)
            .ThenByDescending(item => item.SignedDate).ThenBy(item => item.Id).ToListAsync(token);

    public void AddResult(SalaryResult result) =>
        db.SalaryResults.Add(result);

    public void AddItem(SalaryResultItem staffResult) =>
        db.SalaryResultItems.Add(staffResult);

    public void AddDetail(SalaryResultItemDetail detail) =>
        db.SalaryResultItemDetails.Add(detail);

    private IQueryable<Staff> ActiveStaff() =>
        db.Staff.AsNoTracking().Include(item => item.Person).Include(item => item.SalaryTemplate)
            .Where(item => !item.Voided && !item.Person.Voided);

    private IQueryable<SalaryResult> ExistingResults(Guid periodId) =>
        db.SalaryResults.Where(item => item.SalaryPeriodId == periodId && !item.Voided);
}
