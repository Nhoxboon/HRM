using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class CertificateRepository(HrmDbContext db)
{
    public Task<PageResponse<CertificateDto>> SearchAsync(CertificateSearchRequest request, PersonnelAccess access,
        Func<Certificate, CertificateDto> map, CancellationToken cancellationToken) =>
        SearchQueries.PageAsync(
            SearchQuery(request, access), request, map, cancellationToken);

    public Task<List<Certificate>> SearchAllAsync(CertificateSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) =>
        SearchQuery(request, access).ToListAsync(cancellationToken);

    public Task<List<Certificate>> ListActiveAsync(PersonnelAccess access, CancellationToken cancellationToken) =>
        Readable(access).Where(item => !item.Voided).OrderBy(item => item.Name).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

    public Task<Certificate?> FindReadableAsync(PersonnelAccess access, Guid id, CancellationToken cancellationToken) =>
        Readable(access).SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken);

    public Task<Person?> FindActivePersonAsync(Guid? personId, CancellationToken cancellationToken) =>
        db.Persons.SingleOrDefaultAsync(item => item.Id == personId && !item.Voided, cancellationToken);

    public Task<Certificate?> FindForUpdateAsync(Guid certificateId, CancellationToken cancellationToken) =>
        db.Certificates.Include(item => item.CertificateFile)
            .SingleOrDefaultAsync(item => item.Id == certificateId && !item.Voided, cancellationToken);

    public Task<StoredFile?> FindActiveFileAsync(Guid fileId, CancellationToken cancellationToken) =>
        db.Files.SingleOrDefaultAsync(
            item => item.Id == fileId && !item.Voided, cancellationToken);

    public void Add(Certificate certificate) =>
        db.Certificates.Add(certificate);

    public ValueTask<Certificate?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Certificates.FindAsync([id], cancellationToken);

    private IQueryable<Certificate> Readable(PersonnelAccess access)
    {
        var query = db.Certificates.AsNoTracking().Include(item => item.Person).Include(item => item.CertificateFile);
        return access.CanManage ? query : query.Where(item => !item.Person.Voided && db.Users.Any(user =>
            user.Id == access.UserId && !user.Voided && user.PersonId == item.PersonId));
    }

    private IQueryable<Certificate> SearchQuery(CertificateSearchRequest request, PersonnelAccess access)
    {
        var query = Readable(access).Where(item => item.Voided == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Code, keyword) || EF.Functions.ILike(item.Name, keyword));
        if (SearchQueries.Pattern(request.Code) is { } code)
            query = query.Where(item => EF.Functions.ILike(item.Code, code));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.PersonId is Guid personId) query = query.Where(item => item.PersonId == personId);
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
            "code" => SearchQueries.Sort(query, request, item => item.Code),
            "name" => SearchQueries.Sort(query, request, item => item.Name),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        }).ThenBy(item => item.Id);
    }
}
