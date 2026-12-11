using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using backend_dotnet.Security;

namespace backend_dotnet.Services;

// Service Core: hồ sơ tự cập nhật được xác định từ UserId. Quyền quản lý mới cho phép tra cứu toàn bộ.
public sealed class PersonService(PersonRepository repository, HrmUnitOfWork unitOfWork, FileService files,
    PersonnelMapper mapper)
{
    public Task<PageResponse<PersonDto>> SearchAsync(PersonSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => repository.SearchAsync(request, access, person => mapper.Person(person), cancellationToken);

    public async Task<IReadOnlyList<PersonDto>> ExportAsync(PersonSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => (await repository.SearchAllAsync(request, access, cancellationToken))
        .Select(person => mapper.Person(person)).ToArray();

    public async Task<IReadOnlyList<PersonDto>> GetAllAsync(PersonnelAccess access, CancellationToken cancellationToken) =>
        (await repository.ListActiveAsync(access, cancellationToken)).Select(person => mapper.Person(person)).ToArray();

    public async Task<PersonDto> GetAsync(Guid id, PersonnelAccess access, CancellationToken cancellationToken) =>
        mapper.Person(await repository.FindReadableAsync(access, id, cancellationToken) ?? throw MissingPerson(), includeCertificates: true);

    public async Task<PersonDto?> GetCurrentAsync(Guid userId, CancellationToken cancellationToken)
    {
        var person = await repository.FindCurrentAsync(userId, cancellationToken);
        return person is null ? null : mapper.Person(person, includeCertificates: true);
    }

    public async Task<PersonDto> SaveAsync(Guid? id, PersonFields request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var person = id is Guid personId
            ? await repository.FindForUpdateAsync(personId, cancellationToken) ?? throw MissingPerson()
            : new Person();

        ApplyFields(person, request);
        await ValidateStaffEmailAsync(person, cancellationToken);
        if (!id.HasValue) repository.Add(person);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.Person(person);
    }

    internal static void ApplyFields(Person person, PersonFields request, bool preserveOmitted = false)
    {
        var name = Keep(request.DisplayName, person.DisplayName)?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            name = string.Join(" ", new[] { request.LastName?.Trim(), request.FirstName?.Trim() }.Where(value => !string.IsNullOrEmpty(value)));
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255)
            throw new PersonnelValidationException("Cần nhập tên hiển thị hoặc họ tên hợp lệ.");
        person.DisplayName = name;
        person.FirstName = Keep(request.FirstName?.Trim(), person.FirstName);
        person.LastName = Keep(request.LastName?.Trim(), person.LastName);
        person.BirthDate = Keep(request.BirthDate, person.BirthDate);
        person.BirthPlace = Keep(request.BirthPlace, person.BirthPlace);
        person.Gender = Keep(request.Gender, person.Gender);
        person.PhoneNumber = Keep(request.PhoneNumber, person.PhoneNumber);
        person.IdNumber = Keep(request.IdNumber, person.IdNumber);
        person.IdNumberIssueBy = Keep(request.IdNumberIssueBy, person.IdNumberIssueBy);
        person.IdNumberIssueDate = Keep(request.IdNumberIssueDate, person.IdNumberIssueDate);
        person.Email = Keep(request.Email, person.Email);
        person.MaritalStatus = Keep(request.MaritalStatus, person.MaritalStatus);
        person.TaxCode = Keep(request.TaxCode, person.TaxCode);
        person.EducationLevel = Keep(request.EducationLevel, person.EducationLevel);
        person.Height = Keep(request.Height, person.Height);
        person.Weight = Keep(request.Weight, person.Weight);
        person.UpdatedAt = DateTimeOffset.UtcNow;

        T Keep<T>(T value, T current) => preserveOmitted && value is null ? current : value;
    }

    public async Task<PersonDto> UpdateCurrentAsync(Guid userId, ProfileFields request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var person = await repository.FindCurrentForUpdateAsync(userId, cancellationToken) ?? throw MissingPerson();
        if (!string.IsNullOrWhiteSpace(request.DisplayName)) person.DisplayName = request.DisplayName.Trim();
        if (request.Email is not null) person.Email = request.Email;
        if (request.PhoneNumber is not null) person.PhoneNumber = request.PhoneNumber;
        if (request.BirthDate.HasValue) person.BirthDate = request.BirthDate;
        if (request.Gender.HasValue) person.Gender = request.Gender;
        person.UpdatedAt = DateTimeOffset.UtcNow;
        if (request.Email is not null) await ValidateStaffEmailAsync(person, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.Person(person, includeCertificates: true);
    }

    private async Task ValidateStaffEmailAsync(Person person, CancellationToken cancellationToken)
    {
        if (await repository.HasActiveStaffAsync(person.Id, cancellationToken))
            await ValidateEmploymentEmailAsync(repository, person, cancellationToken);
    }

    internal static async Task ValidateEmploymentEmailAsync(PersonRepository repository, Person person, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(person.Email)) return;
        var email = person.Email.Trim().ToLowerInvariant();
        if (await repository.EmploymentEmailExistsAsync(person.Id, email, token))
            throw new PersonnelValidationException("Email đã được một nhân viên sử dụng.");
    }

    public async Task<PersonDto> UploadAvatarAsync(Guid userId, IFormFile upload, CancellationToken cancellationToken)
    {
        var person = await repository.FindCurrentForUpdateAsync(userId, cancellationToken) ?? throw MissingPerson();
        await files.UploadAsync(upload, userId, cancellationToken, person);
        return mapper.Person(person, includeCertificates: true);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var person = await repository.FindForDeleteAsync(id, cancellationToken) ?? throw MissingPerson();
        if (person.Voided) return;
        person.Voided = true;
        person.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static CatalogNotFoundException MissingPerson() => new("Không tìm thấy hồ sơ cá nhân.");
}
