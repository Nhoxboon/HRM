using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using Cronos;

namespace backend_dotnet.Services;

// Service Core: PostgreSQL giữ duy nhất mã và khóa. Đọc theo khóa luôn thấy giá trị đã lưu.
public sealed class SystemConfigService(SystemConfigRepository repository, HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<SystemConfigDto>> SearchAsync(SystemConfigSearchRequest request, CancellationToken cancellationToken) =>
        repository.SearchAsync(request, ToDto, cancellationToken);

    public async Task<IReadOnlyList<SystemConfigDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await repository.ListActiveAsync(cancellationToken)).Select(ToDto).ToArray();

    public async Task<SystemConfigDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(await repository.FindDetailsAsync(id, cancellationToken)
            ?? throw MissingConfig(id));

    public async Task<SystemConfigDto> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        ToDto(await repository.FindByKeyAsync(key, cancellationToken)
            ?? throw new CatalogNotFoundException($"Không tìm thấy cấu hình với key: {key}."));

    internal Task<string?> GetActiveValueAsync(string key, CancellationToken token) =>
        repository.GetActiveValueAsync(key, token);

    public async Task<SystemConfigDto> SaveAsync(Guid? id, SaveSystemConfigRequest request, CancellationToken cancellationToken)
    {
        var key = request.ConfigKey.Trim();
        if (key == AttendanceAbsenceSchedule.ConfigKey)
        {
            try { AttendanceAbsenceSchedule.Parse(request.ConfigValue); }
            catch (CronFormatException)
            {
                throw new PersonnelValidationException("Lịch đánh dấu vắng phải là cron 6 trường hoặc giờ dạng 23h30, 23:30.");
            }
        }

        var config = id is Guid configId
            ? await repository.FindForUpdateAsync(configId, cancellationToken)
                ?? throw MissingConfig(configId)
            : new SystemConfig { Code = "", Name = request.Name.Trim(), ConfigKey = key };

        config.Name = request.Name.Trim();
        config.Description = request.Description;
        config.ConfigKey = key;
        config.ConfigValue = request.ConfigValue;
        config.NumberOfZero = request.NumberOfZero;
        config.Note = request.Note;
        config.ConfigType = request.ConfigType;
        config.UpdatedAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Code)) config.Code = request.Code.Trim();
        if (!id.HasValue)
        {
            if (config.Code.Length == 0) config.Code = $"CFG-{config.Id:N}";
            repository.Add(config);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(config);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var config = await repository.FindForDeleteAsync(id, cancellationToken) ?? throw MissingConfig(id);
        if (config.Voided) return;
        config.Voided = true;
        config.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static CatalogNotFoundException MissingConfig(Guid id) => new($"Không tìm thấy cấu hình với ID: {id}.");

    private static SystemConfigDto ToDto(SystemConfig item) => new(item.Id, item.Code, item.Name, item.Description,
        item.ConfigKey, item.ConfigValue, item.NumberOfZero, item.Note, item.ConfigType, item.Voided, item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
}
