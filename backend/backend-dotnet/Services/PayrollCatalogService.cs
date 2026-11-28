using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class PayrollCatalogService(HrmDbContext db)
{
    public Task<PageResponse<SalaryTemplateDto>> SearchTemplatesAsync(PayrollSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(Templates(request), request, MapTemplate, token);
    public Task<SalaryTemplateDto[]> ListTemplatesAsync(PayrollSearchRequest request, CancellationToken token) =>
        PayrollQueries.ListAsync(Templates(request), MapTemplate, token);
    public async Task<SalaryTemplateDto> GetTemplateAsync(Guid id, CancellationToken token) =>
        MapTemplate(await PayrollQueries.RequireAsync(db.SalaryTemplates.AsNoTracking(), id, "mẫu lương", token));

    public Task<PageResponse<SalaryTemplateItemDto>> SearchTemplateItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(TemplateItems(request), request, MapTemplateItem, token);
    public Task<SalaryTemplateItemDto[]> ListTemplateItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        PayrollQueries.ListAsync(TemplateItems(request), MapTemplateItem, token);
    public async Task<SalaryTemplateItemDto> GetTemplateItemAsync(Guid id, CancellationToken token) =>
        MapTemplateItem(await PayrollQueries.RequireAsync(ActiveTemplateItems().AsNoTracking().Include(item => item.SalaryTemplate),
            id, "thành phần lương", token));

    public Task<SalaryLineReference[]> OwnTemplateItemOptionsAsync(Guid userId, CancellationToken token) =>
        db.SalaryResultItemDetails.AsNoTracking()
            .Where(item => !item.Voided && !item.SalaryResultItem.Voided && !item.SalaryResultItem.SalaryResult.Voided &&
                !item.SalaryResultItem.SalaryResult.SalaryPeriod.Voided && !item.SalaryResultItem.Staff.Voided &&
                !item.SalaryResultItem.Staff.Person.Voided && db.Users.Any(user => user.Id == userId &&
                    !user.Voided && user.PersonId == item.SalaryResultItem.StaffId))
            .GroupBy(item => item.SalaryTemplateItemId)
            .Select(group => group.OrderByDescending(item => item.UpdatedAt).ThenBy(item => item.Id)
                .Select(item => new SalaryLineReference(item.SalaryTemplateItemId, item.Code, item.Name, item.DisplayOrder))
                .First()).ToArrayAsync(token);

    public Task<PageResponse<SalaryPeriodDto>> SearchPeriodsAsync(PayrollSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(Periods(request), request, MapPeriod, token);
    public Task<SalaryPeriodDto[]> ListPeriodsAsync(PayrollSearchRequest request, CancellationToken token) =>
        PayrollQueries.ListAsync(Periods(request), MapPeriod, token);
    public async Task<SalaryPeriodDto> GetPeriodAsync(Guid id, CancellationToken token) =>
        MapPeriod(await PayrollQueries.RequireAsync(db.SalaryPeriods.AsNoTracking(), id, "kỳ lương", token));

    public async Task<SalaryTemplateDto> SaveTemplateAsync(Guid? id, SaveSalaryTemplateRequest request, CancellationToken token)
    {
        var item = id is Guid key ? await PayrollQueries.RequireAsync(db.SalaryTemplates, key, "mẫu lương", token) : new SalaryTemplate();
        item.Code = request.Code.Trim().ToUpperInvariant();
        item.Name = request.Name.Trim();
        item.Description = PayrollQueries.Optional(request.Description);
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) db.SalaryTemplates.Add(item);
        await db.SaveChangesAsync(token);
        return MapTemplate(item);
    }

    public async Task<SalaryTemplateItemDto> SaveTemplateItemAsync(Guid? id, SaveSalaryTemplateItemRequest request,
        CancellationToken token)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var type = (SalaryItemType)request.SalaryItemType;
        if (code.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_') ||
            code.Length == 0 || char.IsAsciiDigit(code[0]))
            throw new PersonnelValidationException("Mã thành phần phải bắt đầu bằng chữ hoặc _, chỉ chứa chữ ASCII, số và _.");
        if (PayrollRules.IsSystemCode(code) != (type == SalaryItemType.System))
            throw new PersonnelValidationException("Mã hệ thống phải dùng đúng loại dữ liệu hệ thống: LUONG_CO_BAN, SO_NGAY_CONG_THUC_TE, SO_NGAY_CONG_TIEU_CHUAN.");
        var formula = type == SalaryItemType.Formula ? PayrollQueries.Optional(request.Formula)
            ?? throw new PersonnelValidationException("Cần nhập công thức.") : null;
        if (formula is not null)
        {
            try { new PayrollFormula(formula, null).Evaluate(); }
            catch (FormatException error) { throw new PersonnelValidationException(error.Message); }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var template = await PayrollQueries.RequireAsync(db.SalaryTemplates, request.SalaryTemplateId!.Value, "mẫu lương", token);
        var item = id is Guid key ? await PayrollQueries.RequireAsync(ActiveTemplateItems(), key, "thành phần lương", token)
            : new SalaryTemplateItem();
        if (id.HasValue && item.SalaryTemplateId != template.Id &&
            await db.SalaryResultItemDetails.AnyAsync(detail => detail.SalaryTemplateItemId == item.Id, token))
            throw new PayrollConflictException("Không thể chuyển mẫu của thành phần đã có kết quả lương.");
        item.SalaryTemplate = template;
        item.SalaryTemplateId = template.Id;
        item.Code = code;
        item.Name = request.Name.Trim();
        item.DisplayOrder = request.DisplayOrder;
        item.SalaryItemType = type;
        item.Formula = formula;
        item.DefaultAmount = type == SalaryItemType.Fixed ? PayrollRules.RoundValue(request.DefaultAmount ?? 0m) : null;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) db.SalaryTemplateItems.Add(item);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapTemplateItem(item);
    }

    public async Task<SalaryPeriodDto> SavePeriodAsync(Guid? id, SaveSalaryPeriodRequest request, CancellationToken token)
    {
        if (request.StartDate!.Value > request.EndDate!.Value)
            throw new PersonnelValidationException("Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        var item = id is Guid key ? await PayrollQueries.RequireAsync(db.SalaryPeriods, key, "kỳ lương", token) : new SalaryPeriod();
        item.Code = request.Code.Trim().ToUpperInvariant();
        item.Name = request.Name.Trim();
        item.Description = PayrollQueries.Optional(request.Description);
        item.StartDate = request.StartDate.Value;
        item.EndDate = request.EndDate.Value;
        item.SalaryPeriodStatus = (SalaryPeriodStatus)request.SalaryPeriodStatus;
        item.EstimatedWorkingDays = request.EstimatedWorkingDays is decimal days ? PayrollRules.RoundValue(days) : null;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) db.SalaryPeriods.Add(item);
        await db.SaveChangesAsync(token);
        return MapPeriod(item);
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await PayrollQueries.RequireAsync(db.SalaryTemplates, id, "mẫu lương", token);
        if (await db.Staff.AnyAsync(staff => !staff.Voided && staff.SalaryTemplateId == id, token) ||
            await db.SalaryResults.AnyAsync(result => !result.Voided && result.SalaryTemplateId == id, token))
            throw new PayrollConflictException("Mẫu lương đang liên kết với nhân viên hoặc bảng lương.");
        PayrollQueries.Void(item);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task DeletePeriodAsync(Guid id, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await PayrollQueries.RequireAsync(db.SalaryPeriods, id, "kỳ lương", token);
        if (await db.SalaryResults.AnyAsync(result => !result.Voided && result.SalaryPeriodId == id, token))
            throw new PayrollConflictException("Kỳ lương đã có bảng lương.");
        PayrollQueries.Void(item);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task DeleteTemplateItemAsync(Guid id, CancellationToken token)
    {
        PayrollQueries.Void(await PayrollQueries.RequireAsync(ActiveTemplateItems(), id, "thành phần lương", token));
        await db.SaveChangesAsync(token);
    }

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

    private static SalaryTemplateDto MapTemplate(SalaryTemplate item) =>
        new(item.Id, item.Code, item.Name, item.Description, item.Voided, item.CreatedAt, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
    private static SalaryTemplateItemDto MapTemplateItem(SalaryTemplateItem item) =>
        new(item.Id, item.SalaryTemplateId, new(item.SalaryTemplateId, item.SalaryTemplate.Name), item.Code, item.Name,
            item.DisplayOrder, item.SalaryItemType, item.DefaultAmount, item.Formula, item.Voided, item.CreatedAt, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
    private static SalaryPeriodDto MapPeriod(SalaryPeriod item) =>
        new(item.Id, item.Code, item.Name, item.Description, item.StartDate, item.EndDate, item.SalaryPeriodStatus,
            item.EstimatedWorkingDays, item.Voided, item.CreatedAt, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
}
