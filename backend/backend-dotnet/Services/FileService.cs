using System.Data;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using backend_dotnet.Storage;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class FileService(HrmDbContext db, MinioObjectStore storage, ILogger<FileService> logger)
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const long MaxAvatarBytes = 5 * 1024 * 1024;
    public const long MaxUploadRequestBytes = MaxFileBytes + 64 * 1024;

    public Task<StoredFile> UploadAsync(IFormFile upload, Guid userId, CancellationToken cancellationToken,
        Person? avatarFor = null) => StoreAsync(upload, userId, avatarFor, publicCv: false, cancellationToken);

    public Task<StoredFile> UploadPublicCvAsync(IFormFile upload, CancellationToken token) =>
        StoreAsync(upload, null, null, publicCv: true, token);

    private async Task<StoredFile> StoreAsync(IFormFile upload, Guid? userId, Person? avatarFor, bool publicCv,
        CancellationToken cancellationToken)
    {
        var limit = avatarFor is null ? MaxFileBytes : MaxAvatarBytes;
        if (upload.Length <= 0 || upload.Length > limit)
            throw new PersonnelValidationException($"Kích thước tệp phải từ 1 byte đến {limit / 1024 / 1024} MB.");
        var name = Path.GetFileName(upload.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Any(char.IsControl))
            throw new PersonnelValidationException("Tên tệp không hợp lệ.");
        var extension = Path.GetExtension(name).TrimStart('.').ToLowerInvariant();
        if (extension.Length > 16 || extension.Any(value => !char.IsAsciiLetterOrDigit(value)))
            throw new PersonnelValidationException("Phần mở rộng của tệp không hợp lệ.");

        await using var content = upload.OpenReadStream();
        var header = new byte[12];
        var count = await content.ReadAtLeastAsync(header, header.Length, false, cancellationToken);
        content.Position = 0;
        var contentType = publicCv || CvDocumentTypes.HasDocumentExtension(extension)
            ? CvDocumentTypes.Detect(extension, content, header.AsSpan(0, count))
            : DetectContentType(header.AsSpan(0, count));
        if (avatarFor is not null && !contentType.StartsWith("image/", StringComparison.Ordinal))
            throw new PersonnelValidationException("Ảnh đại diện phải là PNG, JPEG, GIF hoặc WebP.");

        var id = Guid.NewGuid();
        var file = new StoredFile
        {
            Id = id, ObjectKey = $"uploads/{id:N}", OwnerUserId = userId, Name = name,
            ContentSize = upload.Length, ContentType = contentType, Extension = extension,
            CvAccessId = publicCv ? Guid.NewGuid() : null,
            PublicCvPendingUntil = publicCv ? DateTimeOffset.UtcNow.AddHours(24) : null
        };

        await storage.PutAsync(file.ObjectKey, content, file.ContentSize, file.ContentType, cancellationToken);
        db.Files.Add(file);
        if (avatarFor is not null)
        {
            avatarFor.Avatar = file;
            avatarFor.UpdatedAt = DateTimeOffset.UtcNow;
        }
        try
        {
            // EF lưu metadata và liên kết ảnh trong cùng một lần ghi. Nếu ghi lỗi, dọn object vừa tải.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception error) when (error is DbUpdateException or OperationCanceledException)
        {
            await CleanupUnrecordedAsync(file);
            throw;
        }
        return file;
    }

    public async Task<StoredFile> GetAuthorizedAsync(Guid id, PersonnelAccess access, CancellationToken cancellationToken)
    {
        var query = db.Files.AsNoTracking().Where(item => item.Id == id && !item.Voided);
        if (!access.CanManage)
        {
            query = query.Where(item => item.OwnerUserId == access.UserId || db.Users.Any(user =>
                user.Id == access.UserId && !user.Voided && user.Person != null && !user.Person.Voided &&
                (user.Person.AvatarId == item.Id || user.Person.Certificates.Any(cert => !cert.Voided && cert.FileId == item.Id))));
        }
        return await query.SingleOrDefaultAsync(cancellationToken) ?? throw MissingFile();
    }

    public async Task<StoredFile> GetForViewAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Files.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken)
        ?? throw MissingFile();

    public async Task<StoredFile> GetCvForViewAsync(Guid accessId, CancellationToken token)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Files.AsNoTracking().SingleOrDefaultAsync(file => file.CvAccessId == accessId && !file.Voided &&
            (file.PublicCvPendingUntil > now || db.Candidates.Any(candidate =>
                candidate.CvFileId == file.Id && !candidate.Voided && !candidate.Person.Voided)), token)
            ?? throw MissingFile();
    }

    public Task StreamAsync(StoredFile file, Stream output, CancellationToken cancellationToken) =>
        storage.CopyToAsync(file.ObjectKey, output, cancellationToken);

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken))
        {
            var file = await db.Files.FindAsync([id], cancellationToken) ?? throw MissingFile();
            if (!file.Voided)
            {
                var inUse = await db.Persons.AnyAsync(item => item.AvatarId == id && !item.Voided, cancellationToken)
                    || await db.Certificates.AnyAsync(item => item.FileId == id && !item.Voided && !item.Person.Voided,
                        cancellationToken)
                    || await db.Candidates.AnyAsync(item => item.CvFileId == id && !item.Voided && !item.Person.Voided,
                        cancellationToken)
                    || await db.FaceRegistrations.AnyAsync(item => item.ManualImageId == id && !item.Voided && !item.Person.Voided,
                        cancellationToken);
                if (inUse) throw new FileInUseException();
                file.Voided = true;
                file.UpdatedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        // Ẩn metadata trước. Nếu MinIO lỗi, DELETE lần sau thử xóa object lại.
        var deleted = await db.Files.FindAsync([id], cancellationToken) ?? throw MissingFile();
        await storage.RemoveAsync(deleted.ObjectKey, cancellationToken);
    }

    private static string DetectContentType(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        if (header.StartsWith(new byte[] { 255, 216, 255 })) return "image/jpeg";
        if (header.StartsWith("GIF87a"u8) || header.StartsWith("GIF89a"u8)) return "image/gif";
        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header[8..].StartsWith("WEBP"u8)) return "image/webp";
        if (header.StartsWith("%PDF-"u8)) return "application/pdf";
        return "application/octet-stream";
    }

    private async Task CleanupUnrecordedAsync(StoredFile file)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            // Nếu xác nhận lưu bị mất sau commit, metadata đã tồn tại và vẫn cần object.
            if (!await db.Files.AsNoTracking().AnyAsync(item => item.Id == file.Id, timeout.Token))
                await storage.RemoveAsync(file.ObjectKey, timeout.Token);
        }
        catch (Exception error)
        {
            logger.LogWarning("Chưa thể xác minh hoặc dọn object {ObjectKey} sau lỗi lưu ({ErrorType}).",
                file.ObjectKey, error.GetType().Name);
        }
    }

    private static CatalogNotFoundException MissingFile() => new("Không tìm thấy tệp.");
}

public sealed class FileInUseException() : Exception("Tệp còn được hồ sơ, chứng chỉ, ứng viên hoặc đăng ký khuôn mặt sử dụng.");
public sealed class PersonnelValidationException(string message) : Exception(message);
