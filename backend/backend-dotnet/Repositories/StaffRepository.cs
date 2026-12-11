using System.Globalization;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class StaffRepository(HrmDbContext db)
{
    public Task<PageResponse<StaffDto>> SearchAsync(StaffSearchRequest request, Func<Staff, StaffDto> map,
        CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, map, token);

    public Task<List<Staff>> SearchAllAsync(StaffSearchRequest request, CancellationToken token) =>
        SearchQuery(request).ToListAsync(token);

    public Task<Staff?> FindDetailsAsync(Guid id, CancellationToken token) =>
        Details(ActiveStaff()).SingleOrDefaultAsync(item => item.Id == id, token);

    public Task<Staff?> FindCurrentAsync(Guid userId, CancellationToken token) =>
        Details(ActiveStaff()).SingleOrDefaultAsync(item => db.Users.Any(user =>
            user.Id == userId && !user.Voided && user.PersonId == item.Id), token);

    public Task<bool> HasActiveSalaryTemplateAsync(Guid templateId, CancellationToken token) =>
        db.SalaryTemplates.AnyAsync(item => item.Id == templateId && !item.Voided, token);

    public Task<Staff?> FindForUpdateAsync(Guid staffId, CancellationToken token) =>
        db.Staff.Include(item => item.Person)
            .SingleOrDefaultAsync(item => item.Id == staffId && !item.Voided && !item.Person.Voided, token);

    public Task<Person?> FindActivePersonAsync(Guid personId, CancellationToken token) =>
        db.Persons.SingleOrDefaultAsync(item => item.Id == personId && !item.Voided, token);

    public Task<bool> HasStaffAsync(Guid personId, CancellationToken token) =>
        db.Staff.AnyAsync(item => item.Id == personId, token);

    public void Add(Staff staff) =>
        db.Staff.Add(staff);

    public ValueTask<Staff?> FindForDeleteAsync(Guid id, CancellationToken token) =>
        db.Staff.FindAsync([id], token);

    private IQueryable<Staff> SearchQuery(StaffSearchRequest request)
    {
        var people = PersonRepository.FilterFields(db.Persons, request).Select(item => item.Id);
        var query = ReadStaff().Where(item => (item.Voided || item.Person.Voided) == (request.Voided ?? false)
            && people.Contains(item.Id));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.StaffCode, keyword) ||
                EF.Functions.ILike(item.Person.DisplayName, keyword) || EF.Functions.ILike(item.Person.Email!, keyword) ||
                EF.Functions.ILike(item.Person.PhoneNumber!, keyword) || EF.Functions.ILike(item.Person.IdNumber!, keyword));
        if (SearchQueries.Pattern(request.StaffCode) is { } code)
            query = query.Where(item => EF.Functions.ILike(item.StaffCode, code));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.EmployeeStatus is int status) query = query.Where(item => item.EmployeeStatus == status);
        if (request.StaffPhase is int phase) query = query.Where(item => item.StaffPhase == phase);
        if (request.RequireAttendance is bool attendance) query = query.Where(item => item.RequireAttendance == attendance);
        if (request.AllowExternalIpTimekeeping is bool external) query = query.Where(item => item.AllowExternalIpTimekeeping == external);
        if (request.SalaryTemplateId is Guid templateId) query = query.Where(item => item.SalaryTemplateId == templateId);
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
            "staffCode" => SearchQueries.Sort(query, request, item => item.StaffCode),
            "employeeStatus" => SearchQueries.Sort(query, request, item => item.EmployeeStatus),
            "staffPhase" => SearchQueries.Sort(query, request, item => item.StaffPhase),
            "startDate" => SearchQueries.Sort(query, request, item => item.StartDate),
            "recruitmentDate" => SearchQueries.Sort(query, request, item => item.RecruitmentDate),
            "displayName" => SearchQueries.Sort(query, request, item => item.Person.DisplayName),
            "firstName" => SearchQueries.Sort(query, request, item => item.Person.FirstName),
            "lastName" => SearchQueries.Sort(query, request, item => item.Person.LastName),
            "email" => SearchQueries.Sort(query, request, item => item.Person.Email),
            "phoneNumber" => SearchQueries.Sort(query, request, item => item.Person.PhoneNumber),
            "birthDate" => SearchQueries.Sort(query, request, item => item.Person.BirthDate),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        }).ThenBy(item => item.Id);
    }

    public Task<List<string>> ListCodesAsync(string prefix, CancellationToken token) =>
        db.Staff.Where(item => item.StaffCode.StartsWith(prefix))
            .Select(item => item.StaffCode).ToListAsync(token);

    private IQueryable<Staff> ReadStaff() => db.Staff.AsNoTracking()
        .Include(item => item.Person).ThenInclude(person => person.Avatar).Include(item => item.SalaryTemplate);

    private IQueryable<Staff> ActiveStaff() => ReadStaff().Where(item => !item.Voided && !item.Person.Voided);

    private static IQueryable<Staff> Details(IQueryable<Staff> query) => query
        .Include(item => item.Person).ThenInclude(person => person.Certificates.Where(item => !item.Voided))
            .ThenInclude(item => item.CertificateFile)
        .Include(item => item.Positions.Where(position => !position.Voided))
        .Include(item => item.Agreements.Where(agreement => !agreement.Voided))
        .AsNoTrackingWithIdentityResolution().AsSplitQuery();

    public Task<Staff?> FindAssignableAsync(Guid? id, Guid? existingId, CancellationToken token) =>
        db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item =>
            item.Id == id && (item.Id == existingId || (!item.Voided && !item.Person.Voided)), token);
}
