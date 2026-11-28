using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class LabourAgreementService(HrmDbContext db)
{
    public Task<PageResponse<LabourAgreementDto>> SearchAsync(LabourAgreementSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, PersonnelMapper.Agreement, token);

    public async Task<IReadOnlyList<LabourAgreementDto>> ExportAsync(LabourAgreementSearchRequest request,
        CancellationToken token) => (await SearchQuery(request).ToListAsync(token))
        .Select(PersonnelMapper.Agreement).ToArray();

    public async Task<LabourAgreementDto> GetAsync(Guid id, CancellationToken token) =>
        PersonnelMapper.Agreement(await ReadAgreements().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, token)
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
            ? await db.LabourAgreements.SingleOrDefaultAsync(item => item.Id == agreementId && !item.Voided, token)
                ?? throw MissingAgreement(agreementId)
            : new StaffLabourAgreement();
        // Hợp đồng lịch sử có thể tiếp tục được chỉnh sửa với nhân viên đã xóa mềm.
        var currentStaffId = agreement.StaffId;
        agreement.Staff = await db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item => item.Id == staffId &&
            (item.Id == currentStaffId || (!item.Voided && !item.Person.Voided)), token)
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
        if (!id.HasValue) db.LabourAgreements.Add(agreement);
        await db.SaveChangesAsync(token);
        return PersonnelMapper.Agreement(agreement);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var agreement = await db.LabourAgreements.FindAsync([id], token) ?? throw MissingAgreement(id);
        if (agreement.Voided) return;
        agreement.Voided = true;
        agreement.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(token);
    }

    private IQueryable<StaffLabourAgreement> SearchQuery(LabourAgreementSearchRequest request)
    {
        var query = ReadAgreements().Where(item => item.Voided == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.LabourAgreementNumber, keyword) ||
                EF.Functions.ILike(item.Staff.StaffCode, keyword) || EF.Functions.ILike(item.Staff.Person.DisplayName, keyword));
        if (SearchQueries.Pattern(request.LabourAgreementNumber) is { } number)
            query = query.Where(item => EF.Functions.ILike(item.LabourAgreementNumber, number));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.StaffId is Guid staffId) query = query.Where(item => item.StaffId == staffId);
        if (request.ContractType is int type) query = query.Where(item => item.ContractType == type);
        if (request.AgreementStatus is int status) query = query.Where(item => item.AgreementStatus == status);
        if (request.FromStartDate is { } fromStart) query = query.Where(item => item.StartDate >= fromStart);
        if (request.ToStartDate is { } toStart) query = query.Where(item => item.StartDate <= toStart);
        if (request.FromEndDate is { } fromEnd) query = query.Where(item => item.EndDate >= fromEnd);
        if (request.ToEndDate is { } toEnd) query = query.Where(item => item.EndDate <= toEnd);
        if (request.FromSignedDate is { } fromSigned) query = query.Where(item => item.SignedDate >= fromSigned);
        if (request.ToSignedDate is { } toSigned) query = query.Where(item => item.SignedDate <= toSigned);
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
            "labourAgreementNumber" => SearchQueries.Sort(query, request, item => item.LabourAgreementNumber),
            "staffCode" => SearchQueries.Sort(query, request, item => item.Staff.StaffCode),
            "displayName" => SearchQueries.Sort(query, request, item => item.Staff.Person.DisplayName),
            "contractType" => SearchQueries.Sort(query, request, item => item.ContractType),
            "agreementStatus" => SearchQueries.Sort(query, request, item => item.AgreementStatus),
            "startDate" => SearchQueries.Sort(query, request, item => item.StartDate),
            "endDate" => SearchQueries.Sort(query, request, item => item.EndDate),
            "signedDate" => SearchQueries.Sort(query, request, item => item.SignedDate),
            "salary" => SearchQueries.Sort(query, request, item => item.Salary),
            "modifyDate" or "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        }).ThenBy(item => item.Id);
    }

    private IQueryable<StaffLabourAgreement> ReadAgreements() => db.LabourAgreements.AsNoTracking()
        .Include(item => item.Staff).ThenInclude(item => item.Person);

    private static CatalogNotFoundException MissingAgreement(Guid id) => new($"Không tìm thấy hợp đồng với ID: {id}.");
}
