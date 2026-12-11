using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

public sealed class PayrollCatalogService(PayrollCatalogRepository repository, HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<SalaryTemplateDto>> SearchTemplatesAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.SearchTemplatesAsync(request, MapTemplate, token);
    public Task<SalaryTemplateDto[]> ListTemplatesAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.ListTemplatesAsync(request, MapTemplate, token);
    public async Task<SalaryTemplateDto> GetTemplateAsync(Guid id, CancellationToken token) =>
        MapTemplate(await repository.GetTemplateAsync(id, token));

    public Task<PageResponse<SalaryTemplateItemDto>> SearchTemplateItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.SearchTemplateItemsAsync(request, MapTemplateItem, token);
    public Task<SalaryTemplateItemDto[]> ListTemplateItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.ListTemplateItemsAsync(request, MapTemplateItem, token);
    public async Task<SalaryTemplateItemDto> GetTemplateItemAsync(Guid id, CancellationToken token) =>
        MapTemplateItem(await repository.GetTemplateItemAsync(id, token));

    public Task<SalaryLineReference[]> OwnTemplateItemOptionsAsync(Guid userId, CancellationToken token) =>
        repository.ListOwnTemplateItemOptionsAsync(userId, token);

    public Task<PageResponse<SalaryPeriodDto>> SearchPeriodsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.SearchPeriodsAsync(request, MapPeriod, token);
    public Task<SalaryPeriodDto[]> ListPeriodsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.ListPeriodsAsync(request, MapPeriod, token);
    public async Task<SalaryPeriodDto> GetPeriodAsync(Guid id, CancellationToken token) =>
        MapPeriod(await repository.GetPeriodAsync(id, token));

    public async Task<SalaryTemplateDto> SaveTemplateAsync(Guid? id, SaveSalaryTemplateRequest request, CancellationToken token)
    {
        var item = id is Guid key ? await repository.GetTemplateForUpdateAsync(key, token) : new SalaryTemplate();
        item.Code = request.Code.Trim().ToUpperInvariant();
        item.Name = request.Name.Trim();
        item.Description = PayrollRules.Optional(request.Description);
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) repository.AddTemplate(item);
        await unitOfWork.SaveChangesAsync(token);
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
        var formula = type == SalaryItemType.Formula ? PayrollRules.Optional(request.Formula)
            ?? throw new PersonnelValidationException("Cần nhập công thức.") : null;
        if (formula is not null)
        {
            try { new PayrollFormula(formula, null).Evaluate(); }
            catch (FormatException error) { throw new PersonnelValidationException(error.Message); }
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var template = await repository.GetTemplateForUpdateAsync(request.SalaryTemplateId!.Value, token);
        var item = id is Guid key ? await repository.GetTemplateItemForUpdateAsync(key, token)
            : new SalaryTemplateItem();
        if (id.HasValue && item.SalaryTemplateId != template.Id &&
            await repository.HasDetailsForTemplateItemAsync(item.Id, token))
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
        if (id is null) repository.AddTemplateItem(item);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapTemplateItem(item);
    }

    public async Task<SalaryPeriodDto> SavePeriodAsync(Guid? id, SaveSalaryPeriodRequest request, CancellationToken token)
    {
        if (request.StartDate!.Value > request.EndDate!.Value)
            throw new PersonnelValidationException("Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        var item = id is Guid key ? await repository.GetPeriodForUpdateAsync(key, token) : new SalaryPeriod();
        item.Code = request.Code.Trim().ToUpperInvariant();
        item.Name = request.Name.Trim();
        item.Description = PayrollRules.Optional(request.Description);
        item.StartDate = request.StartDate.Value;
        item.EndDate = request.EndDate.Value;
        item.SalaryPeriodStatus = (SalaryPeriodStatus)request.SalaryPeriodStatus;
        item.EstimatedWorkingDays = request.EstimatedWorkingDays is decimal days ? PayrollRules.RoundValue(days) : null;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) repository.AddPeriod(item);
        await unitOfWork.SaveChangesAsync(token);
        return MapPeriod(item);
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken token)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await repository.GetTemplateForUpdateAsync(id, token);
        if (await repository.HasStaffUsingTemplateAsync(id, token) ||
            await repository.HasResultsForTemplateAsync(id, token))
            throw new PayrollConflictException("Mẫu lương đang liên kết với nhân viên hoặc bảng lương.");
        PayrollRules.Void(item);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task DeletePeriodAsync(Guid id, CancellationToken token)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await repository.GetPeriodForUpdateAsync(id, token);
        if (await repository.HasResultsForPeriodAsync(id, token))
            throw new PayrollConflictException("Kỳ lương đã có bảng lương.");
        PayrollRules.Void(item);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task DeleteTemplateItemAsync(Guid id, CancellationToken token)
    {
        PayrollRules.Void(await repository.GetTemplateItemForUpdateAsync(id, token));
        await unitOfWork.SaveChangesAsync(token);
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
