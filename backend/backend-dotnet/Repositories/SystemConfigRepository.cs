using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class SystemConfigRepository(HrmDbContext db)
{
    public Task<PageResponse<SystemConfigDto>> SearchAsync(SystemConfigSearchRequest request,
        Func<SystemConfig, SystemConfigDto> map, CancellationToken cancellationToken)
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
        return SearchQueries.PageAsync(ordered.ThenBy(item => item.Id), request, map, cancellationToken);
    }

    public Task<List<SystemConfig>> ListActiveAsync(CancellationToken cancellationToken) =>
        db.SystemConfigs.AsNoTracking().Where(item => !item.Voided).OrderBy(item => item.ConfigKey)
            .ToListAsync(cancellationToken);

    public Task<SystemConfig?> FindDetailsAsync(Guid id, CancellationToken cancellationToken) =>
        db.SystemConfigs.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken);

    public Task<SystemConfig?> FindByKeyAsync(string key, CancellationToken cancellationToken) =>
        db.SystemConfigs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.ConfigKey == key.Trim() && !item.Voided, cancellationToken);

    public Task<string?> GetActiveValueAsync(string key, CancellationToken token) =>
        db.SystemConfigs.AsNoTracking().Where(item => item.ConfigKey == key && !item.Voided)
            .Select(item => item.ConfigValue).SingleOrDefaultAsync(token);

    public Task<SystemConfig?> FindForUpdateAsync(Guid configId, CancellationToken cancellationToken) =>
        db.SystemConfigs.SingleOrDefaultAsync(item => item.Id == configId && !item.Voided, cancellationToken);

    public void Add(SystemConfig config) =>
        db.SystemConfigs.Add(config);

    public ValueTask<SystemConfig?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.SystemConfigs.FindAsync([id], cancellationToken);
}
