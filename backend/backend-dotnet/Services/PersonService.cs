using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: hồ sơ tự cập nhật được xác định từ UserId. Quyền quản lý mới cho phép tra cứu toàn bộ.
public sealed class PersonService(HrmDbContext db, FileService files, PersonnelMapper mapper)
{
    public Task<PageResponse<PersonDto>> SearchAsync(PersonSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => SearchQueries.PageAsync(
            SearchQuery(request, access), request, person => mapper.Person(person), cancellationToken);

    public async Task<IReadOnlyList<PersonDto>> ExportAsync(PersonSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => (await SearchQuery(request, access).ToListAsync(cancellationToken))
        .Select(person => mapper.Person(person)).ToArray();

    public async Task<IReadOnlyList<PersonDto>> GetAllAsync(PersonnelAccess access, CancellationToken cancellationToken) =>
        (await Readable(access).Where(person => !person.Voided).OrderBy(person => person.DisplayName)
            .ThenBy(person => person.Id).ToListAsync(cancellationToken)).Select(person => mapper.Person(person)).ToArray();

    public async Task<PersonDto> GetAsync(Guid id, PersonnelAccess access, CancellationToken cancellationToken) =>
        mapper.Person(await WithCertificates(Readable(access)).SingleOrDefaultAsync(
            person => person.Id == id && !person.Voided, cancellationToken) ?? throw MissingPerson(), includeCertificates: true);

    public async Task<PersonDto?> GetCurrentAsync(Guid userId, CancellationToken cancellationToken)
    {
        var person = await CurrentQuery(userId).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        return person is null ? null : mapper.Person(person, includeCertificates: true);
    }

    public async Task<PersonDto> SaveAsync(Guid? id, PersonFields request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var person = id is Guid personId
            ? await db.Persons.Include(item => item.Avatar).SingleOrDefaultAsync(
                item => item.Id == personId && !item.Voided, cancellationToken) ?? throw MissingPerson()
            : new Person();

        ApplyFields(person, request);
        await ValidateStaffEmailAsync(db, person, cancellationToken);
        if (!id.HasValue) db.Persons.Add(person);
        await db.SaveChangesAsync(cancellationToken);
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
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var person = await CurrentQuery(userId).SingleOrDefaultAsync(cancellationToken) ?? throw MissingPerson();
        if (!string.IsNullOrWhiteSpace(request.DisplayName)) person.DisplayName = request.DisplayName.Trim();
        if (request.Email is not null) person.Email = request.Email;
        if (request.PhoneNumber is not null) person.PhoneNumber = request.PhoneNumber;
        if (request.BirthDate.HasValue) person.BirthDate = request.BirthDate;
        if (request.Gender.HasValue) person.Gender = request.Gender;
        person.UpdatedAt = DateTimeOffset.UtcNow;
        if (request.Email is not null) await ValidateStaffEmailAsync(db, person, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.Person(person, includeCertificates: true);
    }

    private static async Task ValidateStaffEmailAsync(HrmDbContext db, Person person, CancellationToken cancellationToken)
    {
        if (await db.Staff.AnyAsync(item => item.Id == person.Id && !item.Voided, cancellationToken))
            await ValidateEmploymentEmailAsync(db, person, cancellationToken);
    }

    internal static async Task ValidateEmploymentEmailAsync(HrmDbContext db, Person person, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(person.Email)) return;
        var email = person.Email.Trim().ToLowerInvariant();
        if (await db.Staff.AnyAsync(item => item.Id != person.Id && !item.Voided && !item.Person.Voided &&
            item.Person.Email != null && item.Person.Email.Trim().ToLower() == email, token))
            throw new PersonnelValidationException("Email đã được một nhân viên sử dụng.");
    }

    public async Task<PersonDto> UploadAvatarAsync(Guid userId, IFormFile upload, CancellationToken cancellationToken)
    {
        var person = await CurrentQuery(userId).SingleOrDefaultAsync(cancellationToken) ?? throw MissingPerson();
        await files.UploadAsync(upload, userId, cancellationToken, person);
        return mapper.Person(person, includeCertificates: true);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var person = await db.Persons.FindAsync([id], cancellationToken) ?? throw MissingPerson();
        if (person.Voided) return;
        person.Voided = true;
        person.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Person> SearchQuery(PersonSearchRequest request, PersonnelAccess access)
    {
        var query = Readable(access).Where(person => person.Voided == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.DisplayName, keyword) ||
                EF.Functions.ILike(item.FirstName!, keyword) || EF.Functions.ILike(item.LastName!, keyword) ||
                EF.Functions.ILike(item.Email!, keyword) || EF.Functions.ILike(item.PhoneNumber!, keyword) ||
                EF.Functions.ILike(item.IdNumber!, keyword) || EF.Functions.ILike(item.TaxCode!, keyword));
        query = FilterFields(query, request);
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.FromDate is { } start)
        {
            var from = start.ToUniversalTime();
            query = query.Where(item => item.CreatedAt >= from);
        }
        if (request.ToDate is { } end)
        {
            var to = end.ToUniversalTime();
            query = query.Where(item => item.CreatedAt <= to);
        }
        return (request.SortBy switch
        {
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            "firstName" => SearchQueries.Sort(query, request, item => item.FirstName),
            "lastName" => SearchQueries.Sort(query, request, item => item.LastName),
            "displayName" => SearchQueries.Sort(query, request, item => item.DisplayName),
            "email" => SearchQueries.Sort(query, request, item => item.Email),
            "birthDate" => SearchQueries.Sort(query, request, item => item.BirthDate),
            "phoneNumber" => SearchQueries.Sort(query, request, item => item.PhoneNumber),
            "gender" => SearchQueries.Sort(query, request, item => item.Gender),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        }).ThenBy(item => item.Id);
    }

    internal static IQueryable<Person> FilterFields(IQueryable<Person> query, PersonSearchRequest request)
    {
        if (SearchQueries.Pattern(request.DisplayName) is { } displayName)
            query = query.Where(item => EF.Functions.ILike(item.DisplayName, displayName));
        if (SearchQueries.Pattern(request.FirstName) is { } firstName)
            query = query.Where(item => EF.Functions.ILike(item.FirstName!, firstName));
        if (SearchQueries.Pattern(request.LastName) is { } lastName)
            query = query.Where(item => EF.Functions.ILike(item.LastName!, lastName));
        if (SearchQueries.Pattern(request.Email) is { } email)
            query = query.Where(item => EF.Functions.ILike(item.Email!, email));
        if (SearchQueries.Pattern(request.PhoneNumber) is { } phoneNumber)
            query = query.Where(item => EF.Functions.ILike(item.PhoneNumber!, phoneNumber));
        if (SearchQueries.Pattern(request.IdNumber) is { } idNumber)
            query = query.Where(item => EF.Functions.ILike(item.IdNumber!, idNumber));
        if (SearchQueries.Pattern(request.TaxCode) is { } taxCode)
            query = query.Where(item => EF.Functions.ILike(item.TaxCode!, taxCode));
        if (request.Gender is int gender) query = query.Where(item => item.Gender == gender);
        if (request.MaritalStatus is int marital) query = query.Where(item => item.MaritalStatus == marital);
        if (request.EducationLevel is int education) query = query.Where(item => item.EducationLevel == education);
        if (request.FromBirthDate is { } firstBirth) query = query.Where(item => item.BirthDate >= firstBirth);
        if (request.ToBirthDate is { } lastBirth) query = query.Where(item => item.BirthDate <= lastBirth);
        return query;
    }

    private IQueryable<Person> Readable(PersonnelAccess access)
    {
        var query = db.Persons.AsNoTracking().Include(person => person.Avatar);
        return access.CanManage ? query : query.Where(person => db.Users.Any(user =>
            user.Id == access.UserId && !user.Voided && user.PersonId == person.Id));
    }

    private IQueryable<Person> CurrentQuery(Guid userId) => WithCertificates(db.Persons.Include(person => person.Avatar)
        .Where(person => !person.Voided && db.Users.Any(user => user.Id == userId && !user.Voided && user.PersonId == person.Id)));

    private static IQueryable<Person> WithCertificates(IQueryable<Person> query) =>
        query.Include(person => person.Certificates.Where(item => !item.Voided)).ThenInclude(item => item.CertificateFile);

    private static CatalogNotFoundException MissingPerson() => new("Không tìm thấy hồ sơ cá nhân.");
}
