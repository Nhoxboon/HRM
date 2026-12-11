using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class FileRepository(HrmDbContext db)
{
    public void Add(StoredFile file) =>
        db.Files.Add(file);

    public Task<StoredFile?> FindForViewAsync(Guid id, CancellationToken cancellationToken) =>
        db.Files.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken);

    public Task<StoredFile?> FindPublicCvAsync(Guid accessId, DateTimeOffset now, CancellationToken token) =>
        db.Files.AsNoTracking().SingleOrDefaultAsync(file => file.CvAccessId == accessId && !file.Voided &&
            (file.PublicCvPendingUntil > now || db.Candidates.Any(candidate =>
                candidate.CvFileId == file.Id && !candidate.Voided && !candidate.Person.Voided)), token);

    public ValueTask<StoredFile?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Files.FindAsync([id], cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Files.AsNoTracking().AnyAsync(item => item.Id == id, cancellationToken);

    public Task<StoredFile?> FindAuthorizedAsync(Guid id, PersonnelAccess access, CancellationToken cancellationToken)
    {
        var query = db.Files.AsNoTracking().Where(item => item.Id == id && !item.Voided);
        if (!access.CanManage)
        {
            query = query.Where(item => item.OwnerUserId == access.UserId || db.Users.Any(user =>
                user.Id == access.UserId && !user.Voided && user.Person != null && !user.Person.Voided &&
                (user.Person.AvatarId == item.Id || user.Person.Certificates.Any(cert => !cert.Voided && cert.FileId == item.Id))));
        }
        return query.SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> IsReferencedAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Persons.AnyAsync(item => item.AvatarId == id && !item.Voided, cancellationToken)
        || await db.Certificates.AnyAsync(item => item.FileId == id && !item.Voided && !item.Person.Voided, cancellationToken)
        || await db.Candidates.AnyAsync(item => item.CvFileId == id && !item.Voided && !item.Person.Voided, cancellationToken)
        || await db.FaceRegistrations.AnyAsync(item => item.ManualImageId == id && !item.Voided && !item.Person.Voided, cancellationToken);
}
