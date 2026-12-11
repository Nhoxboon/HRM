using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

public sealed class LabourAgreementService(LabourAgreementRepository repository, HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<LabourAgreementDto>> SearchAsync(LabourAgreementSearchRequest request, CancellationToken token) =>
        repository.SearchAsync(request, token);

    public async Task<IReadOnlyList<LabourAgreementDto>> ExportAsync(LabourAgreementSearchRequest request,
        CancellationToken token) => (await repository.SearchAllAsync(request, token))
        .Select(PersonnelMapper.Agreement).ToArray();

    public async Task<LabourAgreementDto> GetAsync(Guid id, CancellationToken token) =>
        PersonnelMapper.Agreement(await repository.FindDetailsAsync(id, token)
            ?? throw MissingAgreement(id));

    public async Task<LabourAgreementDto> SaveAsync(Guid? id, SaveLabourAgreementRequest request, CancellationToken token)
    {
        if (request.Staff is { Id: var nestedId } && request.StaffId is Guid flatId && nestedId != flatId)
            throw new PersonnelValidationException("staff.id và staffId phải trùng nhau.");
        var staffId = request.Staff?.Id ?? request.StaffId;
        if (staffId is null || staffId == Guid.Empty)
            throw new PersonnelValidationException("Cần chọn nhân viên cho hợp đồng.");
        if (request.EndDate < request.StartDate)
            throw new PersonnelValidationException("Ngày kết thúc phải từ ngày bắt đầu trở đi.");

        var agreement = id is Guid agreementId
            ? await repository.FindForUpdateAsync(agreementId, token)
                ?? throw MissingAgreement(agreementId)
            : new StaffLabourAgreement();
        // Hợp đồng lịch sử có thể tiếp tục được chỉnh sửa với nhân viên đã xóa mềm.
        var currentStaffId = agreement.StaffId;
        agreement.Staff = await repository.FindAssignableStaffAsync(staffId, currentStaffId, token)
            ?? throw new CatalogNotFoundException($"Không tìm thấy nhân viên với ID: {staffId}.");
        agreement.StaffId = agreement.Staff.Id;
        agreement.LabourAgreementNumber = request.LabourAgreementNumber.Trim();
        agreement.ContractType = request.ContractType;
        agreement.StartDate = request.StartDate!.Value;
        agreement.EndDate = request.EndDate;
        agreement.DurationMonths = request.DurationMonths;
        agreement.WorkingHour = request.WorkingHour;
        agreement.WorkingHourWeekMin = request.WorkingHourWeekMin;
        agreement.Salary = request.Salary;
        agreement.SignedDate = request.SignedDate;
        agreement.AgreementStatus = request.AgreementStatus;
        agreement.UpdatedAt = DateTimeOffset.UtcNow;
        if (!id.HasValue) repository.Add(agreement);
        await unitOfWork.SaveChangesAsync(token);
        return PersonnelMapper.Agreement(agreement);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var agreement = await repository.FindForDeleteAsync(id, token) ?? throw MissingAgreement(id);
        if (agreement.Voided) return;
        agreement.Voided = true;
        agreement.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(token);
    }

    private static CatalogNotFoundException MissingAgreement(Guid id) => new($"Không tìm thấy hợp đồng với ID: {id}.");
}
