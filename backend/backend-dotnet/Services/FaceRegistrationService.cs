using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using backend_dotnet.Security;
using backend_dotnet.Storage;

namespace backend_dotnet.Services;

public sealed class FaceRegistrationService(FaceRegistrationRepository repository, HrmUnitOfWork unitOfWork, FileLinks links,
    TimeProvider clock)
{
    public Task<PageResponse<FaceRegistrationDto>> SearchAsync(FaceRegistrationSearchRequest request, PersonnelAccess access, CancellationToken token) =>
        repository.SearchAsync(request, access, ToDto, token);

    public async Task<IReadOnlyList<FaceRegistrationDto>> ForPersonAsync(Guid personId, PersonnelAccess access,
        CancellationToken token) => (await repository.ListForPersonAsync(access, personId, token)).Select(ToDto).ToArray();

    public async Task<FaceRegistrationDto> GetAsync(Guid id, PersonnelAccess access, CancellationToken token) =>
        ToDto(await repository.FindReadableAsync(access, id, token) ?? throw Missing());

    public async Task<FaceRegistrationDto> CreateManualAsync(CreateManualFaceRegistrationRequest request,
        CancellationToken token)
    {
        if (request.Person is null || request.Person.Id == Guid.Empty)
            throw new PersonnelValidationException("Cần chọn hồ sơ của người được đăng ký khuôn mặt.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var person = await FindPersonAsync(request.Person.Id, token);
        var image = request.ImageUrl is { } reference ? await FindManualImageAsync(reference.Id, token) : null;
        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        var item = new FaceRegistration
        {
            Person = person, PersonId = person.Id, ManualImage = image, ManualImageId = image?.Id,
            Angle = ManualAngle(request.Angle), ModelVersion = request.ModelVersion?.Trim() ?? "",
            Active = request.IsActive ?? request.Active ?? false,
            CreatedAt = now, UpdatedAt = now
        };
        repository.Add(item);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return ToDto(item);
    }

    public async Task<FaceRegistrationDto> UpdateAsync(Guid id, UpdateFaceRegistrationRequest request, string actor,
        CancellationToken token)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await FindAsync(id, token);
        if (item.AiEmbeddingId is null)
        {
            if (request.Person is { } person && person.Id != item.PersonId)
            {
                item.Person = await FindPersonAsync(person.Id, token);
                item.PersonId = item.Person.Id;
            }
            if (request.ImageUrl is { } reference)
            {
                item.ManualImage = await FindManualImageAsync(reference.Id, token);
                item.ManualImageId = item.ManualImage.Id;
            }
            if (request.Angle is not null) item.Angle = ManualAngle(request.Angle);
        }
        else if ((request.Person is { } person && person.Id != item.PersonId) ||
                 request.ImageUrl is not null || (request.Angle is { } angle && angle != item.Angle))
        {
            throw new PersonnelValidationException("Không thể đổi người, tệp ảnh hoặc góc chụp của đăng ký từ AI.");
        }

        if (!string.IsNullOrWhiteSpace(request.ModelVersion)) item.ModelVersion = request.ModelVersion.Trim();
        SetActive(item, request.IsActive ?? request.Active ?? item.Active, actor);
        item.UpdatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return ToDto(item);
    }

    public async Task DeleteAsync(Guid id, string actor, CancellationToken token)
    {
        var item = await FindAsync(id, token);
        SetActive(item, false, actor);
        item.Voided = true;
        item.UpdatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(token);
    }

    internal async Task ReceiveRegistrationAsync(FaceRegistrationEvent message, CancellationToken token)
    {
        if (message.AiEmbeddingId == Guid.Empty || string.IsNullOrWhiteSpace(message.Username) ||
            message.Username.Length > 100 || message.Angle is not ("front" or "left" or "right") ||
            message.ModelVersion?.Length > 100 || message.ImageObjectKey is not { } key || !IsFaceObjectKey(key))
            throw new InvalidAiEventException("Bản tin đăng ký khuôn mặt không hợp lệ.");

        if (await repository.HasEmbeddingAsync(message.AiEmbeddingId, token)) return;
        var login = AccountQueries.Normalize(message.Username);
        var personId = await repository.FindStaffPersonIdAsync(login, token)
            ?? throw new InvalidAiEventException("Tài khoản đăng ký chưa có nhân viên đang hoạt động.");
        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        repository.Add(new FaceRegistration
        {
            AiEmbeddingId = message.AiEmbeddingId, PersonId = personId, ObjectKey = key,
            Angle = message.Angle, ModelVersion = message.ModelVersion ?? "ArcFace_v1",
            CreatedAt = now, UpdatedAt = now
        });
        await unitOfWork.SaveChangesAsync(token);
    }

    public async Task<(string Key, string ContentType, bool UseFaceBucket)> GetImageAsync(Guid id, CancellationToken token)
    {
        var item = await repository.FindWithImageAsync(id, token) ?? throw Missing();
        if (item.ManualImage is { Voided: false } file) return (file.ObjectKey, file.ContentType, false);
        if (item.AiEmbeddingId.HasValue && ImageContentType(item.ObjectKey) is { } contentType)
            return (item.ObjectKey, contentType, true);
        throw new CatalogNotFoundException("Đăng ký chưa có ảnh.");
    }

    internal static string? ImageContentType(string key) => Path.GetExtension(key).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        ".tiff" or ".tif" => "image/tiff",
        _ => null
    };

    private static bool IsFaceObjectKey(string key) => key.Length <= 255 &&
        key.StartsWith("face-embeddings/", StringComparison.Ordinal) &&
        Guid.TryParseExact(Path.GetFileNameWithoutExtension(key), "D", out _) &&
        key.Count(character => character == '/') == 1 && !key.Contains('\\') && ImageContentType(key) is not null;

    private void SetActive(FaceRegistration item, bool active, string actor)
    {
        if (item.Active == active) return;
        item.Active = active;
        if (item.AiEmbeddingId is null) return;
        // EF lưu trạng thái duyệt và bản tin cần gửi trong cùng một SaveChanges.
        repository.EnqueueApproval(new FaceApprovalOutbox
        {
            FaceRegistrationId = item.Id, IsActive = active, ApprovedBy = actor,
            CreatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow())
        });
    }

    private async Task<FaceRegistration> FindAsync(Guid id, CancellationToken token) =>
        await repository.FindForUpdateAsync(id, token) ?? throw Missing();

    private async Task<Person> FindPersonAsync(Guid id, CancellationToken token) =>
        await repository.FindActivePersonAsync(id, token)
        ?? throw new CatalogNotFoundException("Không tìm thấy hồ sơ cá nhân.");

    private async Task<StoredFile> FindManualImageAsync(Guid id, CancellationToken token)
    {
        var file = await repository.FindActiveFileAsync(id, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy tệp ảnh.");
        if (!file.ContentType.StartsWith("image/", StringComparison.Ordinal) || file.CvAccessId.HasValue)
            throw new PersonnelValidationException("Tệp đính kèm phải là ảnh trong kho hồ sơ.");
        return file;
    }

    private static string ManualAngle(string? value)
    {
        var angle = value?.Trim().ToLowerInvariant() ?? "";
        return angle is "" or "front" or "left" or "right" ? angle :
            throw new PersonnelValidationException("Góc ảnh phải là front, left hoặc right.");
    }

    private FaceRegistrationDto ToDto(FaceRegistration item)
    {
        var imageId = item.AiEmbeddingId.HasValue ? item.Id : item.ManualImage is { Voided: false } file ? file.Id : (Guid?)null;
        return new(item.Id, item.AiEmbeddingId, item.PersonId, new(item.PersonId, item.Person.DisplayName),
            imageId is Guid image ? new(image, links.CreateFaceImage(item.Id)) : null,
            item.Angle, item.ModelVersion, item.Active, item.CreatedAt, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
    }

    private static CatalogNotFoundException Missing() => new("Không tìm thấy đăng ký khuôn mặt.");
}

internal sealed class InvalidAiEventException(string message) : Exception(message);
