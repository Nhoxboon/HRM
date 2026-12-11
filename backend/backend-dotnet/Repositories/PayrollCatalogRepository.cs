using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class PayrollCatalogRepository(HrmDbContext db)
{
    public Task<PageResponse<SalaryTemplateDto>> SearchTemplatesAsync(PayrollSearchRequest request,
        Func<SalaryTemplate, SalaryTemplateDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(Templates(request), request, map, token);

    public Task<SalaryTemplateDto[]> ListTemplatesAsync(PayrollSearchRequest request,
        Func<SalaryTemplate, SalaryTemplateDto> map, CancellationToken token) =>
        PayrollQueries.ListAsync(Templates(request), map, token);

    public Task<SalaryTemplate> GetTemplateAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryTemplates.AsNoTracking(), id, "mẫu lương", token);

    public Task<PageResponse<SalaryTemplateItemDto>> SearchTemplateItemsAsync(PayrollSearchRequest request,
        Func<SalaryTemplateItem, SalaryTemplateItemDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(TemplateItems(request), request, map, token);

    public Task<SalaryTemplateItemDto[]> ListTemplateItemsAsync(PayrollSearchRequest request,
        Func<SalaryTemplateItem, SalaryTemplateItemDto> map, CancellationToken token) =>
        PayrollQueries.ListAsync(TemplateItems(request), map, token);

    public Task<SalaryTemplateItem> GetTemplateItemAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ActiveTemplateItems().AsNoTracking().Include(item => item.SalaryTemplate),
            id, "thành phần lương", token);

    public Task<SalaryLineReference[]> ListOwnTemplateItemOptionsAsync(Guid userId, CancellationToken token) =>
        db.SalaryResultItemDetails.AsNoTracking()
            .Where(item => !item.Voided && !item.SalaryResultItem.Voided && !item.SalaryResultItem.SalaryResult.Voided &&
                !item.SalaryResultItem.SalaryResult.SalaryPeriod.Voided && !item.SalaryResultItem.Staff.Voided &&
                !item.SalaryResultItem.Staff.Person.Voided && db.Users.Any(user => user.Id == userId &&
                    !user.Voided && user.PersonId == item.SalaryResultItem.StaffId))
            .GroupBy(item => item.SalaryTemplateItemId)
            .Select(group => group.OrderByDescending(item => item.UpdatedAt).ThenBy(item => item.Id)
                .Select(item => new SalaryLineReference(item.SalaryTemplateItemId, item.Code, item.Name, item.DisplayOrder))
                .First()).ToArrayAsync(token);

    public Task<PageResponse<SalaryPeriodDto>> SearchPeriodsAsync(PayrollSearchRequest request,
        Func<SalaryPeriod, SalaryPeriodDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(Periods(request), request, map, token);

    public Task<SalaryPeriodDto[]> ListPeriodsAsync(PayrollSearchRequest request, Func<SalaryPeriod, SalaryPeriodDto> map,
        CancellationToken token) =>
        PayrollQueries.ListAsync(Periods(request), map, token);

    public Task<SalaryPeriod> GetPeriodAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryPeriods.AsNoTracking(), id, "kỳ lương", token);

    public Task<SalaryTemplate> GetTemplateForUpdateAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryTemplates, id, "mẫu lương", token);

    public void AddTemplate(SalaryTemplate item) =>
        db.SalaryTemplates.Add(item);

    public Task<SalaryTemplateItem> GetTemplateItemForUpdateAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(ActiveTemplateItems(), id, "thành phần lương", token);

    public Task<bool> HasDetailsForTemplateItemAsync(Guid id, CancellationToken token) =>
        db.SalaryResultItemDetails.AnyAsync(detail => detail.SalaryTemplateItemId == id, token);

    public void AddTemplateItem(SalaryTemplateItem item) =>
        db.SalaryTemplateItems.Add(item);

    public Task<SalaryPeriod> GetPeriodForUpdateAsync(Guid id, CancellationToken token) =>
        PayrollQueries.RequireAsync(db.SalaryPeriods, id, "kỳ lương", token);

    public void AddPeriod(SalaryPeriod item) =>
        db.SalaryPeriods.Add(item);

    public Task<bool> HasStaffUsingTemplateAsync(Guid id, CancellationToken token) =>
        db.Staff.AnyAsync(staff => !staff.Voided && staff.SalaryTemplateId == id, token);

    public Task<bool> HasResultsForTemplateAsync(Guid id, CancellationToken token) =>
        db.SalaryResults.AnyAsync(result => !result.Voided && result.SalaryTemplateId == id, token);

    public Task<bool> HasResultsForPeriodAsync(Guid id, CancellationToken token) =>
        db.SalaryResults.AnyAsync(result => !result.Voided && result.SalaryPeriodId == id, token);

    private IQueryable<SalaryTemplate> Templates(PayrollSearchRequest request)
    {
        var query = PayrollQueries.Filter(db.SalaryTemplates, request);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Code, keyword) || EF.Functions.ILike(item.Name, keyword) ||
                EF.Functions.ILike(item.Description!, keyword));
        if (SearchQueries.Pattern(request.Code) is { } code) query = query.Where(item => EF.Functions.ILike(item.Code, code));
        if (SearchQueries.Pattern(request.Name) is { } name) query = query.Where(item => EF.Functions.ILike(item.Name, name));
        if (SearchQueries.Pattern(request.Description) is { } description)
            query = query.Where(item => EF.Functions.ILike(item.Description!, description));
        return PayrollQueries.Order(request.SortBy switch
        {
            "code" => SearchQueries.Sort(query, request, item => item.Code),
            "name" => SearchQueries.Sort(query, request, item => item.Name),
            "description" => SearchQueries.Sort(query, request, item => item.Description),
            _ => PayrollQueries.Sort(query, request)
        });
    }

    private IQueryable<SalaryTemplateItem> ActiveTemplateItems() => db.SalaryTemplateItems.Where(item => !item.SalaryTemplate.Voided);

    private IQueryable<SalaryTemplateItem> TemplateItems(PayrollSearchRequest request)
    {
        var query = PayrollQueries.Filter(ActiveTemplateItems(), request).Include(item => item.SalaryTemplate).AsQueryable();
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Code, keyword) || EF.Functions.ILike(item.Name, keyword));
        if (SearchQueries.Pattern(request.Code) is { } code) query = query.Where(item => EF.Functions.ILike(item.Code, code));
        if (SearchQueries.Pattern(request.Name) is { } name) query = query.Where(item => EF.Functions.ILike(item.Name, name));
        if (request.SalaryTemplateId is Guid id) query = query.Where(item => item.SalaryTemplateId == id);
        if (request.SalaryItemType is { } type) query = query.Where(item => item.SalaryItemType == type);
        if (request.SortBy is null) request = request with { SortBy = "displayOrder", SortDirection = "ASC" };
        return PayrollQueries.Order(request.SortBy switch
        {
            "code" => SearchQueries.Sort(query, request, item => item.Code),
            "name" => SearchQueries.Sort(query, request, item => item.Name),
            "displayOrder" => SearchQueries.Sort(query, request, item => item.DisplayOrder),
            "salaryItemType" => SearchQueries.Sort(query, request, item => item.SalaryItemType),
            _ => PayrollQueries.Sort(query, request)
        });
    }

    private IQueryable<SalaryPeriod> Periods(PayrollSearchRequest request)
    {
        var query = PayrollQueries.Filter(db.SalaryPeriods, request);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Code, keyword) || EF.Functions.ILike(item.Name, keyword) ||
                EF.Functions.ILike(item.Description!, keyword));
        if (SearchQueries.Pattern(request.Code) is { } code) query = query.Where(item => EF.Functions.ILike(item.Code, code));
        if (SearchQueries.Pattern(request.Name) is { } name) query = query.Where(item => EF.Functions.ILike(item.Name, name));
        if (request.SalaryPeriodStatus is { } status) query = query.Where(item => item.SalaryPeriodStatus == status);
        if (request.StartDateFrom is { } startFrom) query = query.Where(item => item.StartDate >= startFrom);
        if (request.StartDateTo is { } startTo) query = query.Where(item => item.StartDate <= startTo);
        if (request.EndDateFrom is { } endFrom) query = query.Where(item => item.EndDate >= endFrom);
        if (request.EndDateTo is { } endTo) query = query.Where(item => item.EndDate <= endTo);
        return PayrollQueries.Order(request.SortBy switch
        {
            "code" => SearchQueries.Sort(query, request, item => item.Code),
            "name" => SearchQueries.Sort(query, request, item => item.Name),
            "startDate" => SearchQueries.Sort(query, request, item => item.StartDate),
            "endDate" => SearchQueries.Sort(query, request, item => item.EndDate),
            "salaryPeriodStatus" => SearchQueries.Sort(query, request, item => item.SalaryPeriodStatus),
            "estimatedWorkingDays" => SearchQueries.Sort(query, request, item => item.EstimatedWorkingDays),
            _ => PayrollQueries.Sort(query, request)
        });
    }
}
