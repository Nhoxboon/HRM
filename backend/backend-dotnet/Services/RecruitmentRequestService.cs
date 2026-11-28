using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class RecruitmentRequestService(HrmDbContext db)
{
    public Task<PageResponse<RecruitmentRequestDto>> SearchAsync(RecruitmentSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, ToDto, token);

    public async Task<IReadOnlyList<RecruitmentRequestDto>> ExportAsync(RecruitmentSearchRequest request,
        CancellationToken token) => (await SearchQuery(request).ToListAsync(token)).Select(ToDto).ToArray();

    public async Task<IReadOnlyList<CatalogOptionDto>> PublicOptionsAsync(CancellationToken token) =>
        await db.RecruitmentRequests.AsNoTracking().Where(item => !item.Voided && !item.Position.Voided)
            .OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Select(item => new CatalogOptionDto(item.Id, item.Name)).ToListAsync(token);

    public async Task<RecruitmentRequestDto> GetAsync(Guid id, CancellationToken token) =>
        ToDto(await ReadRequests().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, token)
            ?? throw Missing());

    public async Task<RecruitmentRequestDto> SaveAsync(Guid? id, SaveRecruitmentRequest request, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = id is Guid requestId
            ? await db.RecruitmentRequests.SingleOrDefaultAsync(entry => entry.Id == requestId && !entry.Voided, token)
                ?? throw Missing()
            : new RecruitmentRequest();

        var positionId = request.Position?.Id ?? request.PositionId;
        var proposerId = request.Proposer?.Id ?? request.ProposerId;
        var position = await db.Positions.SingleOrDefaultAsync(position => position.Id == positionId &&
            (!position.Voided || position.Id == item.PositionId), token)
            ?? throw new CatalogNotFoundException("Không tìm thấy vị trí cần tuyển.");
        var proposer = await FindStaffAsync(db, proposerId, item.ProposerId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên đề xuất.");

        // Giữ cùng một vị trí giữa yêu cầu và các ứng viên đang liên kết với yêu cầu đó.
        if (id.HasValue && item.PositionId != position.Id && await db.Candidates.AnyAsync(
            candidate => candidate.RecruitmentRequestId == item.Id && !candidate.Voided, token))
            throw new PersonnelValidationException("Yêu cầu đã có ứng viên. Không thể đổi vị trí cần tuyển.");

        item.Code = request.Code.Trim();
        item.Name = request.Name.Trim();
        item.Request = request.Request.Trim();
        item.Description = request.Description ?? item.Description;
        item.ProposalDate = request.ProposalDate!.Value;
        item.PositionId = position.Id;
        item.Position = position;
        item.ProposerId = proposer.Id;
        item.Proposer = proposer;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (!id.HasValue) db.RecruitmentRequests.Add(item);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return ToDto(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var item = await db.RecruitmentRequests.FindAsync([id], token) ?? throw Missing();
        if (item.Voided) return;
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(token);
    }

    internal static Task<Staff?> FindStaffAsync(HrmDbContext db, Guid? id, Guid? existingId, CancellationToken token) =>
        db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item =>
            item.Id == id && (item.Id == existingId || (!item.Voided && !item.Person.Voided)), token);

    private IQueryable<RecruitmentRequest> SearchQuery(RecruitmentSearchRequest request)
    {
        var query = ReadRequests().Where(item => item.Voided == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Code, keyword) ||
                EF.Functions.ILike(item.Name, keyword) || EF.Functions.ILike(item.Request, keyword));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.PositionId is Guid positionId) query = query.Where(item => item.PositionId == positionId);
        if (request.ProposerId is Guid proposerId) query = query.Where(item => item.ProposerId == proposerId);
        if (request.FromDate is { } start)
        {
            var from = DateOnly.FromDateTime(start.DateTime);
            query = query.Where(item => item.ProposalDate >= from);
        }
        if (request.ToDate is { } end)
        {
            var to = DateOnly.FromDateTime(end.DateTime);
            query = query.Where(item => item.ProposalDate <= to);
        }
        return (request.SortBy switch
        {
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            "code" => SearchQueries.Sort(query, request, item => item.Code),
            "name" => SearchQueries.Sort(query, request, item => item.Name),
            "createdAt" => SearchQueries.Sort(query, request, item => item.CreatedAt),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.ProposalDate)
        }).ThenBy(item => item.Id);
    }

    private IQueryable<RecruitmentRequest> ReadRequests() => db.RecruitmentRequests.AsNoTracking()
        .Include(item => item.Position).Include(item => item.Proposer).ThenInclude(item => item.Person);

    private static RecruitmentRequestDto ToDto(RecruitmentRequest item) => new(item.Id, item.Code,
        item.Name, item.ProposalDate, item.Request, item.PositionId, new(item.PositionId, item.Position.Name),
        item.ProposerId, PersonnelMapper.StaffSummary(item.Proposer), item.Description, item.Voided,
        item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };

    private static CatalogNotFoundException Missing() => new("Không tìm thấy yêu cầu tuyển dụng.");
}
