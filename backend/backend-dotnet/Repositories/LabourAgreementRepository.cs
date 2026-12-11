using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Services;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class LabourAgreementRepository(HrmDbContext db)
{
    public Task<PageResponse<LabourAgreementDto>> SearchAsync(LabourAgreementSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, PersonnelMapper.Agreement, token);

    public Task<List<StaffLabourAgreement>> SearchAllAsync(LabourAgreementSearchRequest request, CancellationToken token) =>
        SearchQuery(request).ToListAsync(token);

    public Task<StaffLabourAgreement?> FindDetailsAsync(Guid id, CancellationToken token) =>
        ReadAgreements().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, token);

    public Task<StaffLabourAgreement?> FindForUpdateAsync(Guid agreementId, CancellationToken token) =>
        db.LabourAgreements.SingleOrDefaultAsync(item => item.Id == agreementId && !item.Voided, token);

    public Task<Staff?> FindAssignableStaffAsync(Guid? staffId, Guid currentStaffId, CancellationToken token) =>
        db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item => item.Id == staffId &&
            (item.Id == currentStaffId || (!item.Voided && !item.Person.Voided)), token);

    public void Add(StaffLabourAgreement agreement) =>
        db.LabourAgreements.Add(agreement);

    public ValueTask<StaffLabourAgreement?> FindForDeleteAsync(Guid id, CancellationToken token) =>
        db.LabourAgreements.FindAsync([id], token);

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
}
