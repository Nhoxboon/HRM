using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class PayrollResultService(HrmDbContext db)
{
    public Task<PageResponse<SalaryResultDto>> SearchResultsAsync(PayrollSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(Results(request), request, MapResult, token);
    public Task<SalaryResultDto[]> ListResultsAsync(PayrollSearchRequest request, CancellationToken token) =>
        PayrollQueries.ListAsync(Results(request), MapResult, token);
    public async Task<SalaryResultDto> GetResultAsync(Guid id, CancellationToken token) =>
        MapResult(await PayrollQueries.RequireAsync(ReadResults().AsNoTracking(), id, "bảng lương", token));

    public Task<PageResponse<SalaryResultItemDto>> SearchItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(Items(request), request, MapItem, token);
    public Task<SalaryResultItemDto[]> ListItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        PayrollQueries.ListAsync(Items(request), MapItem, token);
    public async Task<SalaryResultItemDto> GetItemAsync(Guid id, CancellationToken token) =>
        MapItem(await PayrollQueries.RequireAsync(ReadItems().AsNoTracking(), id, "bảng lương nhân viên", token));

    public Task<PageResponse<SalaryResultDetailDto>> SearchDetailsAsync(PayrollSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(Details(request), request, MapDetail, token);
    public Task<SalaryResultDetailDto[]> ListDetailsAsync(PayrollSearchRequest request, CancellationToken token) =>
        PayrollQueries.ListAsync(Details(request), MapDetail, token);
    public async Task<SalaryResultDetailDto> GetDetailAsync(Guid id, CancellationToken token) =>
        MapDetail(await PayrollQueries.RequireAsync(ReadDetails().AsNoTracking(), id, "chi tiết khoản lương", token));

    public Task<PageResponse<SalaryResultDetailDto>> SearchOwnDetailsAsync(Guid userId, PayrollSearchRequest request,
        CancellationToken token)
    {
        // Phạm vi lấy từ tài khoản trong JWT. StaffId và Voided do client gửi không đổi được phạm vi này.
        request = request with { StaffId = null, Voided = false };
        var query = Details(request).Where(item => !item.SalaryResultItem.Staff.Voided &&
            !item.SalaryResultItem.Staff.Person.Voided && db.Users.Any(user => user.Id == userId &&
                !user.Voided && user.PersonId == item.SalaryResultItem.StaffId));
        return SearchQueries.PageAsync(query, request, MapDetail, token);
    }

    public async Task<SalaryResultDto> SaveResultAsync(Guid? id, SaveSalaryResultRequest request, CancellationToken token)
    {
        var periodId = PayrollQueries.RequiredId(request.SalaryPeriodId, request.SalaryPeriod, "kỳ lương");
        var templateId = PayrollQueries.RequiredId(request.SalaryTemplateId, request.SalaryTemplate, "mẫu lương");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var period = await PayrollQueries.RequireAsync(db.SalaryPeriods, periodId, "kỳ lương", token);
        var template = await PayrollQueries.RequireAsync(db.SalaryTemplates, templateId, "mẫu lương", token);
        var item = id is Guid key ? await PayrollQueries.RequireAsync(ReadResults(), key, "bảng lương", token) : new SalaryResult();
        if (id.HasValue && (item.SalaryPeriodId != periodId || item.SalaryTemplateId != templateId) &&
            await db.SalaryResultItems.AnyAsync(staffItem => staffItem.SalaryResultId == item.Id && !staffItem.Voided, token))
            throw new PayrollConflictException("Bảng lương đã có nhân viên. Không thể đổi kỳ hoặc mẫu lương.");
        item.SalaryPeriod = period;
        item.SalaryPeriodId = period.Id;
        item.SalaryTemplate = template;
        item.SalaryTemplateId = template.Id;
        item.Name = request.Name.Trim();
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) db.SalaryResults.Add(item);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapResult(item);
    }

    public async Task<SalaryResultItemDto> SaveItemAsync(Guid? id, SaveSalaryResultItemRequest request, CancellationToken token)
    {
        var resultId = PayrollQueries.RequiredId(request.SalaryResultId, request.SalaryResult, "bảng lương");
        var staffId = PayrollQueries.RequiredId(request.StaffId, request.Staff, "nhân viên");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var result = await PayrollQueries.RequireAsync(ReadResults(), resultId, "bảng lương", token);
        var staff = await db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item =>
            item.Id == staffId && !item.Voided && !item.Person.Voided, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên.");
        var item = id is Guid key ? await PayrollQueries.RequireAsync(ReadItems(), key, "bảng lương nhân viên", token)
            : new SalaryResultItem();
        if (id.HasValue && (item.StaffId != staffId || item.SalaryResultId != resultId) && item.Details.Count > 0)
            throw new PayrollConflictException("Bảng lương nhân viên đã có chi tiết. Không thể đổi nhân viên hoặc bảng lương.");
        item.SalaryResult = result;
        item.SalaryResultId = result.Id;
        item.Staff = staff;
        item.StaffId = staff.Id;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) db.SalaryResultItems.Add(item);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapItem(item);
    }

    public async Task<SalaryResultDetailDto> SaveDetailAsync(Guid? id, SaveSalaryResultDetailRequest request, CancellationToken token)
    {
        var resultItemId = PayrollQueries.RequiredId(request.SalaryResultItemId, request.SalaryResultItem, "bảng lương nhân viên");
        var templateItemId = PayrollQueries.RequiredId(request.SalaryTemplateItemId, request.SalaryTemplateItem, "thành phần lương");
        var value = PayrollRules.RoundValue(request.Value!.Value);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var resultItem = await PayrollQueries.RequireAsync(ReadItems(), resultItemId, "bảng lương nhân viên", token);
        if (resultItem.Staff.Voided || resultItem.Staff.Person.Voided)
            throw new CatalogNotFoundException("Không tìm thấy nhân viên.");
        var detail = id is Guid key ? await PayrollQueries.RequireAsync(ReadDetails(), key, "chi tiết khoản lương", token)
            : new SalaryResultItemDetail();
        if (id.HasValue && detail.SalaryResultItemId != resultItemId)
            throw new PayrollConflictException("Không thể chuyển khoản lương đã lưu sang bảng lương nhân viên khác.");

        if (id is null || detail.SalaryTemplateItemId != templateItemId)
        {
            var templateItem = await PayrollQueries.RequireAsync(db.SalaryTemplateItems.Where(item =>
                item.SalaryTemplateId == resultItem.SalaryResult.SalaryTemplateId), templateItemId, "thành phần của mẫu lương", token);
            PayrollRules.SetLine(detail, templateItem, value);
        }
        else
        {
            detail.Value = value;
            detail.UpdatedAt = DateTimeOffset.UtcNow;
        }

        detail.SalaryResultItem = resultItem;
        detail.SalaryResultItemId = resultItem.Id;
        if (id is null) db.SalaryResultItemDetails.Add(detail);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapDetail(detail);
    }

    public Task DeleteResultAsync(Guid id, CancellationToken token) => DeleteAsync(ReadResults(), id, "bảng lương", token);
    public Task DeleteItemAsync(Guid id, CancellationToken token) => DeleteAsync(ReadItems(), id, "bảng lương nhân viên", token);
    public Task DeleteDetailAsync(Guid id, CancellationToken token) => DeleteAsync(ReadDetails(), id, "chi tiết khoản lương", token);

    private async Task DeleteAsync<T>(IQueryable<T> query, Guid id, string entity, CancellationToken token)
        where T : class, IPayrollRecord
    {
        PayrollQueries.Void(await PayrollQueries.RequireAsync(query, id, entity, token));
        await db.SaveChangesAsync(token);
    }

    private IQueryable<SalaryResult> ReadResults() => db.SalaryResults
        .Where(item => !item.SalaryPeriod.Voided && !item.SalaryTemplate.Voided)
        .Include(item => item.SalaryPeriod).Include(item => item.SalaryTemplate);

    private IQueryable<SalaryResultItem> ReadItems() => db.SalaryResultItems
        .Where(item => !item.SalaryResult.Voided && !item.SalaryResult.SalaryPeriod.Voided && !item.SalaryResult.SalaryTemplate.Voided)
        .Include(item => item.SalaryResult)
        .Include(item => item.Staff).ThenInclude(item => item.Person)
        .Include(item => item.Details.Where(detail => !detail.Voided));

    private IQueryable<SalaryResultItemDetail> ReadDetails() => db.SalaryResultItemDetails
        .Where(item => !item.SalaryResultItem.Voided && !item.SalaryResultItem.SalaryResult.Voided &&
            !item.SalaryResultItem.SalaryResult.SalaryPeriod.Voided && !item.SalaryResultItem.SalaryResult.SalaryTemplate.Voided)
        .Include(item => item.SalaryResultItem).ThenInclude(item => item.SalaryResult)
        .Include(item => item.SalaryResultItem).ThenInclude(item => item.Staff).ThenInclude(item => item.Person);

    private IQueryable<SalaryResult> Results(PayrollSearchRequest request)
    {
        var query = PayrollQueries.Filter(ReadResults(), request);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Name, keyword));
        if (SearchQueries.Pattern(request.Name) is { } name) query = query.Where(item => EF.Functions.ILike(item.Name, name));
        if (request.SalaryPeriodId is Guid periodId) query = query.Where(item => item.SalaryPeriodId == periodId);
        if (request.SalaryTemplateId is Guid templateId) query = query.Where(item => item.SalaryTemplateId == templateId);
        return PayrollQueries.Order(request.SortBy == "name" ? SearchQueries.Sort(query, request, item => item.Name)
            : PayrollQueries.Sort(query, request));
    }

    private IQueryable<SalaryResultItem> Items(PayrollSearchRequest request)
    {
        var query = PayrollQueries.Filter(ReadItems(), request);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Staff.StaffCode, keyword) ||
                EF.Functions.ILike(item.Staff.Person.DisplayName, keyword) || EF.Functions.ILike(item.SalaryResult.Name, keyword));
        if (SearchQueries.Pattern(request.StaffCode) is { } code) query = query.Where(item => EF.Functions.ILike(item.Staff.StaffCode, code));
        if (SearchQueries.Pattern(request.StaffName) is { } name) query = query.Where(item => EF.Functions.ILike(item.Staff.Person.DisplayName, name));
        if (request.SalaryResultId is Guid resultId) query = query.Where(item => item.SalaryResultId == resultId);
        if (request.StaffId is Guid staffId) query = query.Where(item => item.StaffId == staffId);
        return PayrollQueries.Order(request.SortBy switch
        {
            "staffCode" => SearchQueries.Sort(query, request, item => item.Staff.StaffCode),
            "staffName" => SearchQueries.Sort(query, request, item => item.Staff.Person.DisplayName),
            _ => PayrollQueries.Sort(query, request)
        });
    }

    private IQueryable<SalaryResultItemDetail> Details(PayrollSearchRequest request)
    {
        var query = PayrollQueries.Filter(ReadDetails(), request);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Code, keyword) || EF.Functions.ILike(item.Name, keyword) ||
                EF.Functions.ILike(item.SalaryResultItem.Staff.StaffCode, keyword) ||
                EF.Functions.ILike(item.SalaryResultItem.Staff.Person.DisplayName, keyword) ||
                EF.Functions.ILike(item.SalaryResultItem.SalaryResult.Name, keyword));
        if (request.SalaryResultItemId is Guid itemId) query = query.Where(item => item.SalaryResultItemId == itemId);
        if (request.SalaryTemplateItemId is Guid templateItemId) query = query.Where(item => item.SalaryTemplateItemId == templateItemId);
        if (request.StaffId is Guid staffId) query = query.Where(item => item.SalaryResultItem.StaffId == staffId);
        if (request.SalaryPeriodId is Guid periodId) query = query.Where(item => item.SalaryResultItem.SalaryResult.SalaryPeriodId == periodId);
        if (request.MinValue is { } minValue) query = query.Where(item => item.Value >= minValue);
        if (request.MaxValue is { } maxValue) query = query.Where(item => item.Value <= maxValue);
        return PayrollQueries.Order(request.SortBy switch
        {
            "salaryTemplateItem.displayOrder" or "displayOrder" => SearchQueries.Sort(query, request, item => item.DisplayOrder),
            "value" => SearchQueries.Sort(query, request, item => item.Value),
            _ => PayrollQueries.Sort(query, request)
        });
    }

    private static SalaryResultDto MapResult(SalaryResult item) =>
        new(item.Id, item.SalaryPeriodId, new(item.SalaryPeriodId, item.SalaryPeriod.Name),
            item.SalaryTemplateId, new(item.SalaryTemplateId, item.SalaryTemplate.Name),
            item.Name, item.Voided, item.CreatedAt, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };

    private static SalaryResultItemReference ItemReference(SalaryResultItem item) =>
        new(item.Id, new(item.SalaryResultId, item.SalaryResult.Name), PersonnelMapper.StaffSummary(item.Staff));

    private static SalaryResultItemDto MapItem(SalaryResultItem item)
    {
        var reference = ItemReference(item);
        var lines = PayrollRules.OrderedLines(item).ToArray();
        var total = PayrollRules.TotalLine(lines, line => line.Code)?.Value ?? 0m;
        return new(item.Id, item.SalaryResultId, reference.SalaryResult, item.StaffId, reference.Staff,
            lines.Select(line => MapDetail(line, reference)).ToArray(), total, item.Voided, item.CreatedAt, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
    }

    private static SalaryResultDetailDto MapDetail(SalaryResultItemDetail item) => MapDetail(item, ItemReference(item.SalaryResultItem));

    private static SalaryResultDetailDto MapDetail(SalaryResultItemDetail item, SalaryResultItemReference reference) =>
        new(item.Id, item.SalaryResultItemId, reference, item.SalaryTemplateItemId,
            new(item.SalaryTemplateItemId, item.Code, item.Name, item.DisplayOrder), item.Value, item.Voided,
            item.CreatedAt, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
}
