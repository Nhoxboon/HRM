using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class PayrollCalculationService(HrmDbContext db)
{
    public async Task<CalculateSalaryResponse> CalculateOneAsync(CalculateSalaryRequest request, CancellationToken token)
    {
        var staffId = PayrollQueries.RequiredId(request.StaffId, null, "nhân viên");
        return (await CalculateAsync(request, staffId, token)).Single();
    }

    public Task<IReadOnlyList<CalculateSalaryResponse>> CalculateAllAsync(CalculateSalaryRequest request, CancellationToken token)
    {
        if (!request.AllStaff) throw new PersonnelValidationException("Cần chọn tính lương cho tất cả nhân viên.");
        return CalculateAsync(request, null, token);
    }

    private async Task<IReadOnlyList<CalculateSalaryResponse>> CalculateAsync(CalculateSalaryRequest request, Guid? staffId,
        CancellationToken token)
    {
        // Đọc cùng một ảnh chụp dữ liệu và lưu cả đợt trong một transaction PostgreSQL.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var periodId = PayrollQueries.RequiredId(request.SalaryPeriodId, null, "kỳ lương");
        var period = await PayrollQueries.RequireAsync(db.SalaryPeriods, periodId, "kỳ lương", token);
        var activeStaff = db.Staff.AsNoTracking().Include(item => item.Person).Include(item => item.SalaryTemplate)
            .Where(item => !item.Voided && !item.Person.Voided);
        var staff = staffId is Guid id
            ? new[] { await activeStaff.SingleOrDefaultAsync(item => item.Id == id, token)
                ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên.") }
            : await activeStaff.Where(item => item.SalaryTemplate != null && !item.SalaryTemplate.Voided)
                .OrderBy(item => item.StaffCode).ThenBy(item => item.Id).ToArrayAsync(token);
        if (staff.Any(item => item.SalaryTemplate is not { Voided: false }))
            throw new PersonnelValidationException("Nhân viên chưa được gán mẫu lương đang hoạt động.");

        var existingResults = db.SalaryResults.Where(item => item.SalaryPeriodId == periodId && !item.Voided);
        if (request.SalaryResultId is Guid requestedId)
        {
            var requestedResult = await PayrollQueries.RequireAsync(existingResults, requestedId, "bảng lương của kỳ", token);
            if (staff.Any(item => item.SalaryTemplateId != requestedResult.SalaryTemplateId))
                throw new PersonnelValidationException("Bảng lương không dùng mẫu đã gán cho nhân viên.");
        }
        if (staff.Length == 0) return [];

        var templateIds = staff.Select(item => item.SalaryTemplateId!.Value).Distinct().ToArray();
        var staffIds = staff.Select(item => item.Id).ToArray();
        var templateItems = (await db.SalaryTemplateItems.AsNoTracking()
            .Where(item => templateIds.Contains(item.SalaryTemplateId) && !item.Voided).ToListAsync(token))
            .ToLookup(item => item.SalaryTemplateId);
        var results = await existingResults.Where(item => templateIds.Contains(item.SalaryTemplateId))
            .ToDictionaryAsync(item => item.SalaryTemplateId, token);
        var savedItems = (await db.SalaryResultItems
            .Where(item => staffIds.Contains(item.StaffId) && !item.Voided && !item.SalaryResult.Voided &&
                item.SalaryResult.SalaryPeriodId == periodId)
            .Include(item => item.SalaryResult).Include(item => item.Details.Where(detail => !detail.Voided))
            .ToListAsync(token)).ToLookup(item => item.StaffId);

        var schedules = (await WorkScheduleService.CompletedSchedules(db, period.StartDate, period.EndDate)
            .Where(item => staffIds.Contains(item.StaffId))
            .Select(item => new WorkedShift(item.StaffId, item.WorkingDate, item.ShiftWorkType == ShiftWorkType.FullDay ? 1m : 0.5m))
            .ToListAsync(token)).ToLookup(item => item.StaffId);
        var agreements = (await db.LabourAgreements.AsNoTracking()
            .Where(item => staffIds.Contains(item.StaffId) && !item.Voided && item.Salary != null &&
                (item.AgreementStatus == 2 || ((item.AgreementStatus == 3 || item.AgreementStatus == 4) && item.EndDate != null)) &&
                item.StartDate <= period.EndDate && (item.EndDate == null || item.EndDate >= period.StartDate))
            .OrderByDescending(item => item.StartDate).ThenByDescending(item => item.SignedDate.HasValue)
            .ThenByDescending(item => item.SignedDate).ThenBy(item => item.Id).ToListAsync(token)).ToLookup(item => item.StaffId);

        var response = new List<CalculateSalaryResponse>();
        foreach (var employee in staff)
        {
            var template = employee.SalaryTemplate!;
            var saved = savedItems[employee.Id];
            if (saved.Any(item => item.SalaryResult.SalaryTemplateId != template.Id))
                throw new PayrollConflictException($"{employee.StaffCode} đã có bảng lương của kỳ này theo mẫu khác.");
            var lines = CalculateLines(templateItems[template.Id], schedules[employee.Id], agreements[employee.Id], period, employee);

            if (!results.TryGetValue(template.Id, out var result))
            {
                result = new SalaryResult
                {
                    SalaryPeriodId = period.Id,
                    SalaryTemplateId = template.Id,
                    Name = ClipName($"{period.Name} - {template.Name}")
                };
                results.Add(template.Id, result);
                db.SalaryResults.Add(result);
            }

            var staffResult = saved.SingleOrDefault();
            if (staffResult is null)
            {
                staffResult = new SalaryResultItem { SalaryResult = result, SalaryResultId = result.Id, StaffId = employee.Id };
                db.SalaryResultItems.Add(staffResult);
            }
            SaveLines(staffResult, templateItems[template.Id], lines);
            var total = PayrollRules.TotalLine(lines, line => line.Code)!.Value;
            response.Add(new(result.Id, staffResult.Id, employee.Id, employee.StaffCode, employee.Person.DisplayName,
                period.Id, period.Name, total, lines));
        }

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return response;
    }

    private static CalculatedSalaryLineDto[] CalculateLines(IEnumerable<SalaryTemplateItem> items, IEnumerable<WorkedShift> shifts,
        IEnumerable<StaffLabourAgreement> agreements, SalaryPeriod period, Staff staff)
    {
        var ordered = items.OrderBy(item => item.DisplayOrder).ThenBy(item => item.Code, StringComparer.Ordinal)
            .ThenBy(item => item.Id).ToArray();
        if (ordered.Length == 0) throw new PersonnelValidationException($"{staff.StaffCode}: mẫu lương chưa có thành phần.");
        var worked = shifts.ToArray();
        var contracts = agreements.ToArray();
        var days = worked.Sum(shift => shift.Days);

        // Hợp đồng có ngày bắt đầu mới nhất thắng khi chồng ngày. Ca nửa ngày có trọng số 0,5.
        var basicSalary = days == 0m ? contracts.FirstOrDefault()?.Salary ?? 0m :
            worked.Sum(shift => (contracts.FirstOrDefault(contract => contract.StartDate <= shift.Date &&
                (contract.EndDate == null || contract.EndDate >= shift.Date))?.Salary ?? 0m) * shift.Days) / days;
        var variables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            [PayrollRules.BasicSalary] = basicSalary,
            [PayrollRules.ActualDays] = days,
            [PayrollRules.StandardDays] = period.EstimatedWorkingDays ?? 22m
        };
        var lines = new List<CalculatedSalaryLineDto>();
        foreach (var item in ordered)
        {
            try
            {
                var value = item.SalaryItemType switch
                {
                    SalaryItemType.Fixed => item.DefaultAmount ?? 0m,
                    SalaryItemType.System when PayrollRules.IsSystemCode(item.Code) => variables[item.Code],
                    SalaryItemType.Formula when !string.IsNullOrWhiteSpace(item.Formula) =>
                        new PayrollFormula(item.Formula, variables).Evaluate(),
                    _ => throw new FormatException("Loại hoặc cấu hình thành phần lương không hợp lệ.")
                };
                // Các biến nội bộ giữ độ chính xác decimal. Chỉ giá trị DTO và cột tiền được làm tròn.
                variables[item.Code] = value;
                lines.Add(new(item.Id, item.Code, item.Name, item.SalaryItemType, PayrollRules.RoundValue(value), item.DisplayOrder));
            }
            catch (Exception error) when (error is FormatException or OverflowException or PersonnelValidationException)
            {
                var reason = error is OverflowException ? "Giá trị công thức vượt giới hạn decimal." : error.Message;
                throw new PersonnelValidationException($"{staff.StaffCode} · {item.Code} · {reason}");
            }
        }
        return lines.ToArray();
    }

    private void SaveLines(SalaryResultItem result, IEnumerable<SalaryTemplateItem> template, CalculatedSalaryLineDto[] calculated)
    {
        var active = result.Details.ToDictionary(item => item.SalaryTemplateItemId);
        var definitions = template.ToDictionary(item => item.Id);
        foreach (var line in calculated)
        {
            if (!active.Remove(line.SalaryTemplateItemId, out var detail))
            {
                detail = new SalaryResultItemDetail { SalaryResultItem = result, SalaryResultItemId = result.Id };
                db.SalaryResultItemDetails.Add(detail);
            }
            PayrollRules.SetLine(detail, definitions[line.SalaryTemplateItemId], line.Value);
        }
        foreach (var stale in active.Values) PayrollQueries.Void(stale);
        result.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string ClipName(string name) => name.Length <= 255 ? name : name[..255];
    private sealed record WorkedShift(Guid StaffId, DateOnly Date, decimal Days);
}
