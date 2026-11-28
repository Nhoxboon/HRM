using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Cronos;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: PostgreSQL giữ duy nhất mã và khóa. Đọc theo khóa luôn thấy giá trị đã lưu.
public sealed class SystemConfigService(HrmDbContext db)
{
    public Task<PageResponse<SystemConfigDto>> SearchAsync(SystemConfigSearchRequest request, CancellationToken cancellationToken)
    {
        var query = db.SystemConfigs.AsNoTracking().Where(item => item.Voided == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
        {
            query = query.Where(item => EF.Functions.ILike(item.Name, keyword) ||
                EF.Functions.ILike(item.Code, keyword) || EF.Functions.ILike(item.ConfigKey, keyword) ||
                (item.ConfigValue != null && EF.Functions.ILike(item.ConfigValue, keyword)) ||
                (item.Note != null && EF.Functions.ILike(item.Note, keyword)) ||
                (item.Description != null && EF.Functions.ILike(item.Description, keyword)));
        }
        if (SearchQueries.Pattern(request.ConfigKey) is { } key)
            query = query.Where(item => EF.Functions.ILike(item.ConfigKey, key));
        if (request.ConfigType is int type) query = query.Where(item => item.ConfigType == type);
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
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
        var ordered = request.SortBy switch
        {
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            "code" => SearchQueries.Sort(query, request, item => item.Code),
            "name" => SearchQueries.Sort(query, request, item => item.Name),
            "configKey" => SearchQueries.Sort(query, request, item => item.ConfigKey),
            "configValue" => SearchQueries.Sort(query, request, item => item.ConfigValue),
            "configType" => SearchQueries.Sort(query, request, item => item.ConfigType),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        };
        return SearchQueries.PageAsync(ordered.ThenBy(item => item.Id), request, ToDto, cancellationToken);
    }

    public async Task<IReadOnlyList<SystemConfigDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await db.SystemConfigs.AsNoTracking().Where(item => !item.Voided).OrderBy(item => item.ConfigKey)
            .ToListAsync(cancellationToken)).Select(ToDto).ToArray();

    public async Task<SystemConfigDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(await db.SystemConfigs.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken)
            ?? throw MissingConfig(id));

    public async Task<SystemConfigDto> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        ToDto(await db.SystemConfigs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.ConfigKey == key.Trim() && !item.Voided, cancellationToken)
            ?? throw new CatalogNotFoundException($"Không tìm thấy cấu hình với key: {key}."));

    internal Task<string?> GetActiveValueAsync(string key, CancellationToken token) =>
        db.SystemConfigs.AsNoTracking().Where(item => item.ConfigKey == key && !item.Voided)
            .Select(item => item.ConfigValue).SingleOrDefaultAsync(token);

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
            ? await db.SystemConfigs.SingleOrDefaultAsync(item => item.Id == configId && !item.Voided, cancellationToken)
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
            db.SystemConfigs.Add(config);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(config);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var config = await db.SystemConfigs.FindAsync([id], cancellationToken) ?? throw MissingConfig(id);
        if (config.Voided) return;
        config.Voided = true;
        config.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static CatalogNotFoundException MissingConfig(Guid id) => new($"Không tìm thấy cấu hình với ID: {id}.");

    private static SystemConfigDto ToDto(SystemConfig item) => new(item.Id, item.Code, item.Name, item.Description,
        item.ConfigKey, item.ConfigValue, item.NumberOfZero, item.Note, item.ConfigType, item.Voided, item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
}
