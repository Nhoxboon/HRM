using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class PayrollResultRepository(HrmDbContext db)
{
    public Task<PageResponse<SalaryResultDto>> SearchResultsAsync(PayrollSearchRequest request,
        Func<SalaryResult, SalaryResultDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(Results(request), request, map, token);

    public Task<SalaryResultDto[]> ListResultsAsync(PayrollSearchRequest request, Func<SalaryResult, SalaryResultDto> map,
        CancellationToken token) =>
        PayrollQueries.ListAsync(Results(request), map, token);

    public Task<SalaryResult> GetResultAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ReadResults().AsNoTracking(), id, "bảng lương", token);

    public Task<PageResponse<SalaryResultItemDto>> SearchItemsAsync(PayrollSearchRequest request,
        Func<SalaryResultItem, SalaryResultItemDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(Items(request), request, map, token);

    public Task<SalaryResultItemDto[]> ListItemsAsync(PayrollSearchRequest request,
        Func<SalaryResultItem, SalaryResultItemDto> map, CancellationToken token) =>
        PayrollQueries.ListAsync(Items(request), map, token);

    public Task<SalaryResultItem> GetItemAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ReadItems().AsNoTracking(), id, "bảng lương nhân viên", token);

    public Task<PageResponse<SalaryResultDetailDto>> SearchDetailsAsync(PayrollSearchRequest request,
        Func<SalaryResultItemDetail, SalaryResultDetailDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(Details(request), request, map, token);

    public Task<SalaryResultDetailDto[]> ListDetailsAsync(PayrollSearchRequest request,
        Func<SalaryResultItemDetail, SalaryResultDetailDto> map, CancellationToken token) =>
        PayrollQueries.ListAsync(Details(request), map, token);

    public Task<SalaryResultItemDetail> GetDetailAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ReadDetails().AsNoTracking(), id, "chi tiết khoản lương", token);

    public Task<SalaryPeriod> GetPeriodForUpdateAsync(Guid periodId, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryPeriods, periodId, "kỳ lương", token);

    public Task<SalaryTemplate> GetTemplateForUpdateAsync(Guid templateId, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryTemplates, templateId, "mẫu lương", token);

    public Task<SalaryResult> GetResultForUpdateAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ReadResults(), id, "bảng lương", token);

    public Task<bool> HasItemsAsync(Guid resultId, CancellationToken token) =>
        db.SalaryResultItems.AnyAsync(staffItem => staffItem.SalaryResultId == resultId && !staffItem.Voided, token);

    public void AddResult(SalaryResult item) =>
        db.SalaryResults.Add(item);

    public Task<Staff?> FindStaffAsync(Guid staffId, CancellationToken token) =>
        db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item =>
            item.Id == staffId && !item.Voided && !item.Person.Voided, token);

    public Task<SalaryResultItem> GetItemForUpdateAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ReadItems(), id, "bảng lương nhân viên", token);

    public void AddItem(SalaryResultItem item) =>
        db.SalaryResultItems.Add(item);

    public Task<SalaryResultItemDetail> GetDetailForUpdateAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ReadDetails(), id, "chi tiết khoản lương", token);

    public Task<SalaryTemplateItem> GetItemFromTemplateAsync(Guid templateId, Guid templateItemId, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryTemplateItems.Where(item =>
            item.SalaryTemplateId == templateId), templateItemId, "thành phần của mẫu lương", token);

    public void AddDetail(SalaryResultItemDetail detail) =>
        db.SalaryResultItemDetails.Add(detail);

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

    public Task<PageResponse<SalaryResultDetailDto>> SearchOwnDetailsAsync(Guid userId, PayrollSearchRequest request,
        Func<SalaryResultItemDetail, SalaryResultDetailDto> map, CancellationToken token)
    {
        var query = Details(request).Where(item => !item.SalaryResultItem.Staff.Voided &&
            !item.SalaryResultItem.Staff.Person.Voided && db.Users.Any(user => user.Id == userId &&
                !user.Voided && user.PersonId == item.SalaryResultItem.StaffId));
        return SearchQueries.PageAsync(query, request, map, token);
    }
}
