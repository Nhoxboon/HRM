using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class StaffService(HrmDbContext db, PersonnelMapper mapper)
{
    public Task<PageResponse<StaffDto>> SearchAsync(StaffSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, item => mapper.Staff(item), token);

    public async Task<IReadOnlyList<StaffDto>> ExportAsync(StaffSearchRequest request, CancellationToken token) =>
        (await SearchQuery(request).ToListAsync(token)).Select(item => mapper.Staff(item)).ToArray();

    public Task<IReadOnlyList<StaffDto>> GetAllAsync(CancellationToken token) =>
        ExportAsync(new() { SortBy = "displayName", SortDirection = "ASC" }, token);

    public async Task<StaffDto> GetAsync(Guid id, CancellationToken token) =>
        mapper.Staff(await Details(ActiveStaff()).SingleOrDefaultAsync(item => item.Id == id, token)
            ?? throw MissingStaff(id), detail: true);

    public async Task<StaffDto?> GetCurrentAsync(Guid userId, CancellationToken token)
    {
        var staff = await Details(ActiveStaff()).SingleOrDefaultAsync(item => db.Users.Any(user =>
            user.Id == userId && !user.Voided && user.PersonId == item.Id), token);
        return staff is null ? null : mapper.Staff(staff, detail: true);
    }

    public async Task<StaffDto> SaveAsync(Guid? id, SaveStaffRequest request, CancellationToken token)
    {
        if (id.HasValue && request.PersonId.HasValue && id != request.PersonId)
            throw new PersonnelValidationException("Không thể đổi hồ sơ gốc của nhân viên.");

        // Một transaction dùng chung khi tạo/cập nhật Person và Staff. PostgreSQL cũng kiểm tra cạnh tranh.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        if (request.SalaryTemplate is { } salaryTemplate &&
            !await db.SalaryTemplates.AnyAsync(item => item.Id == salaryTemplate.Id && !item.Voided, token))
            throw new CatalogNotFoundException("Không tìm thấy mẫu lương.");
        Staff staff;
        if (id is Guid staffId)
        {
            staff = await db.Staff.Include(item => item.Person)
                .SingleOrDefaultAsync(item => item.Id == staffId && !item.Voided && !item.Person.Voided, token)
                ?? throw MissingStaff(staffId);
        }
        else
        {
            var person = request.PersonId is Guid personId
                ? await db.Persons.SingleOrDefaultAsync(item => item.Id == personId && !item.Voided, token)
                    ?? throw new CatalogNotFoundException("Không tìm thấy hồ sơ cá nhân.")
                : new Person();
            if (request.PersonId.HasValue && await db.Staff.AnyAsync(item => item.Id == person.Id, token))
                throw new PersonnelValidationException("Hồ sơ này đã có bản ghi nhân viên.");
            staff = new Staff { Id = person.Id, Person = person };
            db.Staff.Add(staff);
        }

        var changesProfile = !id.HasValue || request.Email is not null;
        PersonService.ApplyFields(staff.Person, request, preserveOmitted: true);
        if (changesProfile)
        {
            var email = staff.Person.Email?.Trim();
            if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
                throw new PersonnelValidationException("Cần nhập email nhân viên hợp lệ.");
            staff.Person.Email = email;
            await PersonService.ValidateEmploymentEmailAsync(db, staff.Person, token);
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
        await db.SaveChangesAsync(token);
        var saved = await GetAsync(staff.Id, token);
        await transaction.CommitAsync(token);
        return saved;
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var staff = await db.Staff.FindAsync([id], token) ?? throw MissingStaff(id);
        if (staff.Voided) return;
        staff.Voided = true;
        staff.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(token);
    }

    private IQueryable<Staff> SearchQuery(StaffSearchRequest request)
    {
        var people = PersonService.FilterFields(db.Persons, request).Select(item => item.Id);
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

    private async Task<string> NextCodeAsync(CancellationToken token)
    {
        var vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        var month = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, vietnam).ToString("yyMM", CultureInfo.InvariantCulture);
        var prefix = $"NV{month}";
        var codes = await db.Staff.Where(item => item.StaffCode.StartsWith(prefix))
            .Select(item => item.StaffCode).ToListAsync(token);
        var last = codes.Select(code => int.TryParse(code.AsSpan(prefix.Length), NumberStyles.None,
            CultureInfo.InvariantCulture, out var number) ? number : 0).DefaultIfEmpty().Max();
        return prefix + (last + 1L).ToString("D4", CultureInfo.InvariantCulture);
    }

    private IQueryable<Staff> ReadStaff() => db.Staff.AsNoTracking()
        .Include(item => item.Person).ThenInclude(person => person.Avatar).Include(item => item.SalaryTemplate);

    private IQueryable<Staff> ActiveStaff() => ReadStaff().Where(item => !item.Voided && !item.Person.Voided);

    private static IQueryable<Staff> Details(IQueryable<Staff> query) => query
        .Include(item => item.Person).ThenInclude(person => person.Certificates.Where(item => !item.Voided))
            .ThenInclude(item => item.CertificateFile)
        .Include(item => item.Positions.Where(position => !position.Voided))
        .Include(item => item.Agreements.Where(agreement => !agreement.Voided))
        .AsNoTrackingWithIdentityResolution().AsSplitQuery();

    private static CatalogNotFoundException MissingStaff(Guid id) => new($"Không tìm thấy nhân viên với ID: {id}.");
}
