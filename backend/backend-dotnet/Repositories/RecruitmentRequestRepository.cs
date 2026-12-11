using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class RecruitmentRequestRepository(HrmDbContext db)
{
    public Task<PageResponse<RecruitmentRequestDto>> SearchAsync(RecruitmentSearchRequest request,
        Func<RecruitmentRequest, RecruitmentRequestDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, map, token);

    public Task<List<RecruitmentRequest>> SearchAllAsync(RecruitmentSearchRequest request, CancellationToken token) =>
        SearchQuery(request).ToListAsync(token);

    public Task<List<CatalogOptionDto>> ListPublicOptionsAsync(CancellationToken token) =>
        db.RecruitmentRequests.AsNoTracking().Where(item => !item.Voided && !item.Position.Voided)
            .OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Select(item => new CatalogOptionDto(item.Id, item.Name)).ToListAsync(token);

    public Task<RecruitmentRequest?> FindDetailsAsync(Guid id, CancellationToken token) =>
        ReadRequests().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, token);

    public Task<RecruitmentRequest?> FindForUpdateAsync(Guid requestId, CancellationToken token) =>
        db.RecruitmentRequests.SingleOrDefaultAsync(entry => entry.Id == requestId && !entry.Voided, token);

    public Task<Position?> FindAssignablePositionAsync(Guid? positionId, Guid existingId, CancellationToken token) =>
        db.Positions.SingleOrDefaultAsync(position => position.Id == positionId &&
            (!position.Voided || position.Id == existingId), token);

    public Task<bool> HasActiveCandidatesAsync(Guid id, CancellationToken token) =>
        db.Candidates.AnyAsync(
            candidate => candidate.RecruitmentRequestId == id && !candidate.Voided, token);

    public void Add(RecruitmentRequest item) =>
        db.RecruitmentRequests.Add(item);

    public ValueTask<RecruitmentRequest?> FindForDeleteAsync(Guid id, CancellationToken token) =>
        db.RecruitmentRequests.FindAsync([id], token);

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
}
