using System.ComponentModel.DataAnnotations;

namespace backend_dotnet.Contracts;

public sealed record SaveSystemConfigRequest(
    [Required, StringLength(255)] string Name,
    [Required, StringLength(255)] string ConfigKey,
    [StringLength(255)] string? Code,
    [StringLength(255)] string? Description,
    [StringLength(2222)] string? ConfigValue,
    int? NumberOfZero,
    [StringLength(2222)] string? Note,
    int? ConfigType);

public sealed record SystemConfigSearchRequest : SearchPageRequest
{
    public string? ConfigKey { get; init; }
    public int? ConfigType { get; init; }
}

public sealed record SystemConfigDto(Guid Id, string Code, string Name, string? Description, string ConfigKey,
    string? ConfigValue, int? NumberOfZero, string? Note, int? ConfigType, bool Voided,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;
