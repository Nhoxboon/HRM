using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: chứng chỉ thuộc một Person và có thể tham chiếu metadata của một tệp.
public sealed class CertificateService(HrmDbContext db, PersonnelMapper mapper)
{
    public Task<PageResponse<CertificateDto>> SearchAsync(CertificateSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => SearchQueries.PageAsync(
            SearchQuery(request, access), request, item => mapper.Certificate(item), cancellationToken);

    public async Task<IReadOnlyList<CertificateDto>> ExportAsync(CertificateSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => (await SearchQuery(request, access).ToListAsync(cancellationToken))
        .Select(item => mapper.Certificate(item)).ToArray();

    public async Task<IReadOnlyList<CertificateDto>> GetAllAsync(PersonnelAccess access, CancellationToken cancellationToken) =>
        (await Readable(access).Where(item => !item.Voided).OrderBy(item => item.Name).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken)).Select(item => mapper.Certificate(item)).ToArray();

    public async Task<CertificateDto> GetAsync(Guid id, PersonnelAccess access, CancellationToken cancellationToken) =>
        mapper.Certificate(await Readable(access).SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken)
        ?? throw MissingCertificate());

    public async Task<CertificateDto> SaveAsync(Guid? id, SaveCertificateRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var personId = request.Person?.Id ?? request.PersonId;
        if (!personId.HasValue || personId == Guid.Empty) throw new PersonnelValidationException("Cần chọn người sở hữu chứng chỉ.");
        var person = await db.Persons.SingleOrDefaultAsync(item => item.Id == personId && !item.Voided, cancellationToken)
            ?? throw new CatalogNotFoundException("Không tìm thấy người sở hữu chứng chỉ.");
        var certificate = id is Guid certificateId
            ? await db.Certificates.Include(item => item.CertificateFile)
                .SingleOrDefaultAsync(item => item.Id == certificateId && !item.Voided, cancellationToken)
                ?? throw MissingCertificate()
            : new Certificate();

        // Form React hiện không gửi fileId khi sửa. Giữ tệp đã gắn trong trường hợp đó.
        if ((request.CertificateFile?.Id ?? request.FileId) is Guid fileId)
        {
            certificate.CertificateFile = await db.Files.SingleOrDefaultAsync(
                item => item.Id == fileId && !item.Voided, cancellationToken)
                ?? throw new CatalogNotFoundException("Không tìm thấy tệp chứng chỉ.");
            certificate.FileId = fileId;
        }
        certificate.Person = person;
        certificate.PersonId = person.Id;
        certificate.Name = request.Name.Trim();
        certificate.Description = request.Description;
        certificate.UpdatedAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Code)) certificate.Code = request.Code.Trim();
        if (!id.HasValue)
        {
            if (certificate.Code.Length == 0) certificate.Code = $"CERT-{certificate.Id:N}";
            db.Certificates.Add(certificate);
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.Certificate(certificate);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Certificates.FindAsync([id], cancellationToken) ?? throw MissingCertificate();
        if (item.Voided) return;
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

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

    private static CatalogNotFoundException MissingCertificate() => new("Không tìm thấy chứng chỉ.");
}
