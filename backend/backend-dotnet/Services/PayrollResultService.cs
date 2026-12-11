using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

public sealed class PayrollResultService(PayrollResultRepository repository, HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<SalaryResultDto>> SearchResultsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.SearchResultsAsync(request, MapResult, token);
    public Task<SalaryResultDto[]> ListResultsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.ListResultsAsync(request, MapResult, token);
    public async Task<SalaryResultDto> GetResultAsync(Guid id, CancellationToken token) =>
        MapResult(await repository.GetResultAsync(id, token));

    public Task<PageResponse<SalaryResultItemDto>> SearchItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.SearchItemsAsync(request, MapItem, token);
    public Task<SalaryResultItemDto[]> ListItemsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.ListItemsAsync(request, MapItem, token);
    public async Task<SalaryResultItemDto> GetItemAsync(Guid id, CancellationToken token) =>
        MapItem(await repository.GetItemAsync(id, token));

    public Task<PageResponse<SalaryResultDetailDto>> SearchDetailsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.SearchDetailsAsync(request, MapDetail, token);
    public Task<SalaryResultDetailDto[]> ListDetailsAsync(PayrollSearchRequest request, CancellationToken token) =>
        repository.ListDetailsAsync(request, MapDetail, token);
    public async Task<SalaryResultDetailDto> GetDetailAsync(Guid id, CancellationToken token) =>
        MapDetail(await repository.GetDetailAsync(id, token));

    public Task<PageResponse<SalaryResultDetailDto>> SearchOwnDetailsAsync(Guid userId, PayrollSearchRequest request,
        CancellationToken token)
    {
        // Phạm vi lấy từ tài khoản trong JWT. StaffId và Voided do client gửi không đổi được phạm vi này.
        request = request with { StaffId = null, Voided = false };
        return repository.SearchOwnDetailsAsync(userId, request, MapDetail, token);
    }

    public async Task<SalaryResultDto> SaveResultAsync(Guid? id, SaveSalaryResultRequest request, CancellationToken token)
    {
        var periodId = PayrollRules.RequiredId(request.SalaryPeriodId, request.SalaryPeriod, "kỳ lương");
        var templateId = PayrollRules.RequiredId(request.SalaryTemplateId, request.SalaryTemplate, "mẫu lương");
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var period = await repository.GetPeriodForUpdateAsync(periodId, token);
        var template = await repository.GetTemplateForUpdateAsync(templateId, token);
        var item = id is Guid key ? await repository.GetResultForUpdateAsync(key, token) : new SalaryResult();
        if (id.HasValue && (item.SalaryPeriodId != periodId || item.SalaryTemplateId != templateId) &&
            await repository.HasItemsAsync(item.Id, token))
            throw new PayrollConflictException("Bảng lương đã có nhân viên. Không thể đổi kỳ hoặc mẫu lương.");
        item.SalaryPeriod = period;
        item.SalaryPeriodId = period.Id;
        item.SalaryTemplate = template;
        item.SalaryTemplateId = template.Id;
        item.Name = request.Name.Trim();
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) repository.AddResult(item);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapResult(item);
    }

    public async Task<SalaryResultItemDto> SaveItemAsync(Guid? id, SaveSalaryResultItemRequest request, CancellationToken token)
    {
        var resultId = PayrollRules.RequiredId(request.SalaryResultId, request.SalaryResult, "bảng lương");
        var staffId = PayrollRules.RequiredId(request.StaffId, request.Staff, "nhân viên");
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var result = await repository.GetResultForUpdateAsync(resultId, token);
        var staff = await repository.FindStaffAsync(staffId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên.");
        var item = id is Guid key ? await repository.GetItemForUpdateAsync(key, token)
            : new SalaryResultItem();
        if (id.HasValue && (item.StaffId != staffId || item.SalaryResultId != resultId) && item.Details.Count > 0)
            throw new PayrollConflictException("Bảng lương nhân viên đã có chi tiết. Không thể đổi nhân viên hoặc bảng lương.");
        item.SalaryResult = result;
        item.SalaryResultId = result.Id;
        item.Staff = staff;
        item.StaffId = staff.Id;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (id is null) repository.AddItem(item);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapItem(item);
    }

    public async Task<SalaryResultDetailDto> SaveDetailAsync(Guid? id, SaveSalaryResultDetailRequest request, CancellationToken token)
    {
        var resultItemId = PayrollRules.RequiredId(request.SalaryResultItemId, request.SalaryResultItem, "bảng lương nhân viên");
        var templateItemId = PayrollRules.RequiredId(request.SalaryTemplateItemId, request.SalaryTemplateItem, "thành phần lương");
        var value = PayrollRules.RoundValue(request.Value!.Value);
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var resultItem = await repository.GetItemForUpdateAsync(resultItemId, token);
        if (resultItem.Staff.Voided || resultItem.Staff.Person.Voided)
            throw new CatalogNotFoundException("Không tìm thấy nhân viên.");
        var detail = id is Guid key ? await repository.GetDetailForUpdateAsync(key, token)
            : new SalaryResultItemDetail();
        if (id.HasValue && detail.SalaryResultItemId != resultItemId)
            throw new PayrollConflictException("Không thể chuyển khoản lương đã lưu sang bảng lương nhân viên khác.");

        if (id is null || detail.SalaryTemplateItemId != templateItemId)
        {
            var templateItem = await repository.GetItemFromTemplateAsync(resultItem.SalaryResult.SalaryTemplateId, templateItemId, token);
            PayrollRules.SetLine(detail, templateItem, value);
        }
        else
        {
            detail.Value = value;
            detail.UpdatedAt = DateTimeOffset.UtcNow;
        }

        detail.SalaryResultItem = resultItem;
        detail.SalaryResultItemId = resultItem.Id;
        if (id is null) repository.AddDetail(detail);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return MapDetail(detail);
    }

    public async Task DeleteResultAsync(Guid id, CancellationToken token)
    {
        PayrollRules.Void(await repository.GetResultForUpdateAsync(id, token));
        await unitOfWork.SaveChangesAsync(token);
    }

    public async Task DeleteItemAsync(Guid id, CancellationToken token)
    {
        PayrollRules.Void(await repository.GetItemForUpdateAsync(id, token));
        await unitOfWork.SaveChangesAsync(token);
    }

    public async Task DeleteDetailAsync(Guid id, CancellationToken token)
    {
        PayrollRules.Void(await repository.GetDetailForUpdateAsync(id, token));
        await unitOfWork.SaveChangesAsync(token);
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
