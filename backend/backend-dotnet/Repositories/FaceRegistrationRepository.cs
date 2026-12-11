using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class FaceRegistrationRepository(HrmDbContext db)
{
    public Task<PageResponse<FaceRegistrationDto>> SearchAsync(FaceRegistrationSearchRequest request, PersonnelAccess access, Func<FaceRegistration, FaceRegistrationDto> map,
        CancellationToken token)
    {
        var query = Readable(access);
        if (request.PersonId is Guid personId) query = query.Where(item => item.PersonId == personId);
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if ((request.IsActive ?? request.Active) is bool active) query = query.Where(item => item.Active == active);
        if (!string.IsNullOrWhiteSpace(request.ModelVersion))
            query = query.Where(item => item.ModelVersion == request.ModelVersion);
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Person.DisplayName, keyword));
        var ordered = request.SortBy switch
        {
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            "isActive" or "active" => SearchQueries.Sort(query, request, item => item.Active),
            "modelVersion" => SearchQueries.Sort(query, request, item => item.ModelVersion),
            "displayName" => SearchQueries.Sort(query, request, item => item.Person.DisplayName),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        };
        return SearchQueries.PageAsync(ordered.ThenBy(item => item.Id), request, map, token);
    }

    public Task<List<FaceRegistration>> ListForPersonAsync(PersonnelAccess access, Guid personId, CancellationToken token) =>
        Readable(access).Where(item => item.PersonId == personId)
        .OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);

    public Task<FaceRegistration?> FindReadableAsync(PersonnelAccess access, Guid id, CancellationToken token) =>
        Readable(access).SingleOrDefaultAsync(item => item.Id == id, token);

    public void Add(FaceRegistration item) =>
        db.FaceRegistrations.Add(item);

    public Task<bool> HasEmbeddingAsync(Guid embeddingId, CancellationToken token) =>
        db.FaceRegistrations.AnyAsync(item => item.AiEmbeddingId == embeddingId, token);

    public Task<Guid?> FindStaffPersonIdAsync(string? login, CancellationToken token) =>
        db.Users.Where(user => !user.Voided && user.NormalizedUsername == login &&
                user.Person != null && !user.Person.Voided && user.Person.Staff != null && !user.Person.Staff.Voided)
            .Select(user => user.PersonId).SingleOrDefaultAsync(token);

    public Task<FaceRegistration?> FindWithImageAsync(Guid id, CancellationToken token) =>
        db.FaceRegistrations.AsNoTracking().Include(face => face.ManualImage)
            .SingleOrDefaultAsync(face => face.Id == id && !face.Voided && !face.Person.Voided, token);

    public void EnqueueApproval(FaceApprovalOutbox item) =>
        db.FaceApprovalOutbox.Add(item);

    private IQueryable<FaceRegistration> Readable(PersonnelAccess access)
    {
        var query = db.FaceRegistrations.AsNoTracking().Include(item => item.Person).Include(item => item.ManualImage)
            .Where(item => !item.Voided && !item.Person.Voided);
        return access.CanManage ? query : query.Where(item => db.Users.Any(user =>
            user.Id == access.UserId && !user.Voided && user.PersonId == item.PersonId));
    }

    public Task<FaceRegistration?> FindForUpdateAsync(Guid id, CancellationToken token) =>
        db.FaceRegistrations.Include(item => item.Person).Include(item => item.ManualImage)
            .SingleOrDefaultAsync(item => item.Id == id && !item.Voided && !item.Person.Voided, token);

    public Task<Person?> FindActivePersonAsync(Guid id, CancellationToken token) =>
        db.Persons.SingleOrDefaultAsync(person => person.Id == id && !person.Voided, token);

    public Task<StoredFile?> FindActiveFileAsync(Guid id, CancellationToken token) =>
        db.Files.SingleOrDefaultAsync(item => item.Id == id && !item.Voided, token);
}
