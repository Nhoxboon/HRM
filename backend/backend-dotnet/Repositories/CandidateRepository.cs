using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class CandidateRepository(HrmDbContext db)
{
    public Task<PageResponse<CandidateDto>> SearchAsync(CandidateSearchRequest request, Func<Candidate, CandidateDto> map,
        CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, map, token);

    public Task<List<Candidate>> SearchAllAsync(CandidateSearchRequest request, CancellationToken token) =>
        SearchQuery(request).ToListAsync(token);

    public Task<Candidate?> FindDetailsAsync(Guid id, CancellationToken token) =>
        Active(ReadCandidates()).SingleOrDefaultAsync(item => item.Id == id, token);

    public Task<Candidate?> FindPublicAsync(Guid accessId, CancellationToken token) =>
        Active(ReadCandidates()).SingleOrDefaultAsync(item => item.PublicAccessId == accessId, token);

    public Task<Candidate?> FindVerifiedAsync(string code, string phone, CancellationToken token) =>
        Active(ReadCandidates()).SingleOrDefaultAsync(item =>
            item.PublicAccessId != null && item.CandidateCode == code && item.Person.PhoneNumber == phone, token);

    public Task<Candidate?> FindForScoringAsync(Guid id, CancellationToken token) =>
        Active(ReadCandidates(track: true)).SingleOrDefaultAsync(item => item.Id == id, token);

    public ValueTask<Candidate?> FindForDeleteAsync(Guid id, CancellationToken token) =>
        db.Candidates.FindAsync([id], token);

    public Task<Candidate?> FindForSaveAsync(Guid id, bool isPublic, CancellationToken token)
    {
        var candidates = Active(ReadCandidates(track: true));
        return (isPublic ? candidates.Where(item => item.PublicAccessId == id) : candidates.Where(item => item.Id == id))
            .SingleOrDefaultAsync(token);
    }

    public void Add(Candidate candidate) =>
        db.Candidates.Add(candidate);

    public Task<Position?> FindAssignablePositionAsync(Guid? positionId, Guid existingId, CancellationToken token) =>
        db.Positions.SingleOrDefaultAsync(position => position.Id == positionId &&
            (!position.Voided || position.Id == existingId), token);

    public Task<RecruitmentRequest?> FindAssignableRequestAsync(Guid requestId, Guid? existingId, CancellationToken token) =>
        db.RecruitmentRequests.SingleOrDefaultAsync(entry => entry.Id == requestId &&
            (!entry.Voided || entry.Id == existingId), token);

    public Task<StoredFile?> FindCvAsync(Guid id, bool isPublic, DateTimeOffset now, CancellationToken token)
    {
        var files = db.Files.Where(file => !file.Voided);
        files = isPublic
            ? files.Where(file => file.CvAccessId == id && file.OwnerUserId == null && file.PublicCvPendingUntil > now)
            : files.Where(file => file.Id == id && file.OwnerUserId != null);
        return files.SingleOrDefaultAsync(token);
    }

    public Task<bool> IsCvUsedByAnotherCandidateAsync(Guid candidateId, Guid fileId, CancellationToken token) =>
        db.Candidates.AnyAsync(
            other => other.Id != candidateId && other.CvFileId == fileId, token);

    private IQueryable<Candidate> SearchQuery(CandidateSearchRequest request)
    {
        var query = ReadCandidates().Where(item => (item.Voided || item.Person.Voided) == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.CandidateCode, keyword) ||
                EF.Functions.ILike(item.Person.DisplayName, keyword) || EF.Functions.ILike(item.Person.Email!, keyword) ||
                EF.Functions.ILike(item.Person.PhoneNumber!, keyword));
        if (SearchQueries.Pattern(request.CandidateCode) is { } code)
            query = query.Where(item => EF.Functions.ILike(item.CandidateCode, code));
        if (SearchQueries.Pattern(request.PersonName) is { } name)
            query = query.Where(item => EF.Functions.ILike(item.Person.DisplayName, name));
        if (SearchQueries.Pattern(request.PersonEmail) is { } email)
            query = query.Where(item => EF.Functions.ILike(item.Person.Email!, email));
        if (SearchQueries.Pattern(request.PersonPhone) is { } phone)
            query = query.Where(item => EF.Functions.ILike(item.Person.PhoneNumber!, phone));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.PositionId is Guid positionId) query = query.Where(item => item.PositionId == positionId);
        if (request.IntroducerId is Guid introducerId) query = query.Where(item => item.IntroducerId == introducerId);
        if (request.RecruitmentRequestId is Guid requestId) query = query.Where(item => item.RecruitmentRequestId == requestId);
        if (request.CandidateStatus is int status) query = query.Where(item => item.CandidateStatus == status);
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
            "candidateCode" => SearchQueries.Sort(query, request, item => item.CandidateCode),
            "candidateStatus" => SearchQueries.Sort(query, request, item => item.CandidateStatus),
            "displayName" => SearchQueries.Sort(query, request, item => item.Person.DisplayName),
            "submissionDate" => SearchQueries.Sort(query, request, item => item.SubmissionDate),
            "interviewDate" => SearchQueries.Sort(query, request, item => item.InterviewDate),
            "score" => SearchQueries.Sort(query, request, item => item.Score),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        }).ThenBy(item => item.Id);
    }

    private IQueryable<Candidate> ReadCandidates(bool track = false) =>
        (track ? db.Candidates : db.Candidates.AsNoTracking()).Include(item => item.Person)
        .Include(item => item.Position).Include(item => item.RecruitmentRequest)
        .Include(item => item.Introducer).ThenInclude(item => item!.Person).Include(item => item.CvFile);

    private static IQueryable<Candidate> Active(IQueryable<Candidate> query) =>
        query.Where(item => !item.Voided && !item.Person.Voided);
}
