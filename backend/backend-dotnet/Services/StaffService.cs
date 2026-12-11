using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

public sealed class StaffService(StaffRepository repository, PersonRepository people, HrmUnitOfWork unitOfWork,
    PersonnelMapper mapper)
{
    public Task<PageResponse<StaffDto>> SearchAsync(StaffSearchRequest request, CancellationToken token) =>
        repository.SearchAsync(request, item => mapper.Staff(item), token);

    public async Task<IReadOnlyList<StaffDto>> ExportAsync(StaffSearchRequest request, CancellationToken token) =>
        (await repository.SearchAllAsync(request, token)).Select(item => mapper.Staff(item)).ToArray();

    public Task<IReadOnlyList<StaffDto>> GetAllAsync(CancellationToken token) =>
        ExportAsync(new() { SortBy = "displayName", SortDirection = "ASC" }, token);

    public async Task<StaffDto> GetAsync(Guid id, CancellationToken token) =>
        mapper.Staff(await repository.FindDetailsAsync(id, token)
            ?? throw MissingStaff(id), detail: true);

    public async Task<StaffDto?> GetCurrentAsync(Guid userId, CancellationToken token)
    {
        var staff = await repository.FindCurrentAsync(userId, token);
        return staff is null ? null : mapper.Staff(staff, detail: true);
    }

    public async Task<StaffDto> SaveAsync(Guid? id, SaveStaffRequest request, CancellationToken token)
    {
        if (id.HasValue && request.PersonId.HasValue && id != request.PersonId)
            throw new PersonnelValidationException("Không thể đổi hồ sơ gốc của nhân viên.");

        // Một transaction dùng chung khi tạo/cập nhật Person và Staff. PostgreSQL cũng kiểm tra cạnh tranh.
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        if (request.SalaryTemplate is { } salaryTemplate &&
            !await repository.HasActiveSalaryTemplateAsync(salaryTemplate.Id, token))
            throw new CatalogNotFoundException("Không tìm thấy mẫu lương.");
        Staff staff;
        if (id is Guid staffId)
        {
            staff = await repository.FindForUpdateAsync(staffId, token)
                ?? throw MissingStaff(staffId);
        }
        else
        {
            var person = request.PersonId is Guid personId
                ? await repository.FindActivePersonAsync(personId, token)
                    ?? throw new CatalogNotFoundException("Không tìm thấy hồ sơ cá nhân.")
                : new Person();
            if (request.PersonId.HasValue && await repository.HasStaffAsync(person.Id, token))
                throw new PersonnelValidationException("Hồ sơ này đã có bản ghi nhân viên.");
            staff = new Staff { Id = person.Id, Person = person };
            repository.Add(staff);
        }

        var changesProfile = !id.HasValue || request.Email is not null;
        PersonService.ApplyFields(staff.Person, request, preserveOmitted: true);
        if (changesProfile)
        {
            var email = staff.Person.Email?.Trim();
            if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
                throw new PersonnelValidationException("Cần nhập email nhân viên hợp lệ.");
            staff.Person.Email = email;
            await PersonService.ValidateEmploymentEmailAsync(people, staff.Person, token);
        }

        if (!string.IsNullOrWhiteSpace(request.StaffCode))
            staff.StaffCode = request.StaffCode.Trim().ToUpperInvariant();
        else if (!id.HasValue)
            staff.StaffCode = await NextCodeAsync(token);

        if (request.HasRecruitmentDate) staff.RecruitmentDate = request.RecruitmentDate;
        if (request.HasStartDate) staff.StartDate = request.StartDate;
        staff.ApprenticeDays = request.ApprenticeDays ?? staff.ApprenticeDays;
        staff.EmployeeStatus = request.EmployeeStatus ?? staff.EmployeeStatus;
        staff.StaffPhase = request.StaffPhase ?? staff.StaffPhase;
        staff.RequireAttendance = request.RequireAttendance ?? staff.RequireAttendance;
        staff.AllowExternalIpTimekeeping = request.AllowExternalIpTimekeeping ?? staff.AllowExternalIpTimekeeping;
        if (request.HasSalaryTemplate) staff.SalaryTemplateId = request.SalaryTemplate?.Id;
        staff.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(token);
        var saved = await GetAsync(staff.Id, token);
        await transaction.CommitAsync(token);
        return saved;
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var staff = await repository.FindForDeleteAsync(id, token) ?? throw MissingStaff(id);
        if (staff.Voided) return;
        staff.Voided = true;
        staff.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(token);
    }

    private async Task<string> NextCodeAsync(CancellationToken token)
    {
        var vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        var month = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, vietnam).ToString("yyMM", CultureInfo.InvariantCulture);
        var prefix = $"NV{month}";
        var codes = await repository.ListCodesAsync(prefix, token);
        var last = codes.Select(code => int.TryParse(code.AsSpan(prefix.Length), NumberStyles.None,
            CultureInfo.InvariantCulture, out var number) ? number : 0).DefaultIfEmpty().Max();
        return prefix + (last + 1L).ToString("D4", CultureInfo.InvariantCulture);
    }

    private static CatalogNotFoundException MissingStaff(Guid id) => new($"Không tìm thấy nhân viên với ID: {id}.");
}
