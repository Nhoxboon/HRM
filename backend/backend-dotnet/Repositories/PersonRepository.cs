using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class PersonRepository(HrmDbContext db)
{
    public Task<PageResponse<PersonDto>> SearchAsync(PersonSearchRequest request, PersonnelAccess access,
        Func<Person, PersonDto> map, CancellationToken cancellationToken) =>
        SearchQueries.PageAsync(
            SearchQuery(request, access), request, map, cancellationToken);

    public Task<List<Person>> SearchAllAsync(PersonSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) =>
        SearchQuery(request, access).ToListAsync(cancellationToken);

    public Task<List<Person>> ListActiveAsync(PersonnelAccess access, CancellationToken cancellationToken) =>
        Readable(access).Where(person => !person.Voided).OrderBy(person => person.DisplayName)
            .ThenBy(person => person.Id).ToListAsync(cancellationToken);

    public Task<Person?> FindReadableAsync(PersonnelAccess access, Guid id, CancellationToken cancellationToken) =>
        WithCertificates(Readable(access)).SingleOrDefaultAsync(
            person => person.Id == id && !person.Voided, cancellationToken);

    public Task<Person?> FindCurrentAsync(Guid userId, CancellationToken cancellationToken) =>
        CurrentQuery(userId).AsNoTracking().SingleOrDefaultAsync(cancellationToken);

    public Task<Person?> FindForUpdateAsync(Guid personId, CancellationToken cancellationToken) =>
        db.Persons.Include(item => item.Avatar).SingleOrDefaultAsync(
            item => item.Id == personId && !item.Voided, cancellationToken);

    public void Add(Person person) =>
        db.Persons.Add(person);

    public Task<Person?> FindCurrentForUpdateAsync(Guid userId, CancellationToken cancellationToken) =>
        CurrentQuery(userId).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> HasActiveStaffAsync(Guid personId, CancellationToken cancellationToken) =>
        db.Staff.AnyAsync(item => item.Id == personId && !item.Voided, cancellationToken);

    public Task<bool> EmploymentEmailExistsAsync(Guid personId, string email, CancellationToken token) =>
        db.Staff.AnyAsync(item => item.Id != personId && !item.Voided && !item.Person.Voided &&
            item.Person.Email != null && item.Person.Email.Trim().ToLower() == email, token);

    public ValueTask<Person?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Persons.FindAsync([id], cancellationToken);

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
}
