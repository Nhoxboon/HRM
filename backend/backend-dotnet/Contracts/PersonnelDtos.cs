using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace backend_dotnet.Contracts;

public sealed record FileDescriptionDto(Guid Id, string Name, string ContentType, long ContentSize,
    string Extension, string FilePath, string Url, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;

public sealed record PersonSummaryDto(Guid Id, string DisplayName);

public record ProfileFields
{
    [StringLength(255)] public string? DisplayName { get; init; }
    [StringLength(255)] public string? Email { get; init; }
    [StringLength(255)] public string? PhoneNumber { get; init; }
    public DateOnly? BirthDate { get; init; }
    public int? Gender { get; init; }
}

public record PersonFields : ProfileFields
{
    [StringLength(255)] public string? FirstName { get; init; }
    [StringLength(255)] public string? LastName { get; init; }
    [StringLength(255)] public string? BirthPlace { get; init; }
    [StringLength(255)] public string? IdNumber { get; init; }
    [StringLength(255)] public string? IdNumberIssueBy { get; init; }
    public DateOnly? IdNumberIssueDate { get; init; }
    public int? MaritalStatus { get; init; }
    [StringLength(255)] public string? TaxCode { get; init; }
    public int? EducationLevel { get; init; }
    public double? Height { get; init; }
    public double? Weight { get; init; }
}

public record PersonDto : PersonFields
{
    public Guid Id { get; init; }
    public bool Voided { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? CreatedBy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? UpdatedBy { get; init; }
    public FileDescriptionDto? Avatar { get; init; }
    public IReadOnlyList<CertificateDto>? Certificates { get; init; }
}

public record PersonSearchRequest : SearchPageRequest
{
    public string? DisplayName { get; init; }
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public string? IdNumber { get; init; }
    public string? TaxCode { get; init; }
    public int? Gender { get; init; }
    public int? MaritalStatus { get; init; }
    public int? EducationLevel { get; init; }
    public DateOnly? FromBirthDate { get; init; }
    public DateOnly? ToBirthDate { get; init; }
}

public sealed record SaveCertificateRequest(
    [Required, StringLength(255)] string Name,
    [StringLength(255)] string? Code,
    [StringLength(255)] string? Description,
    Guid? PersonId,
    Guid? FileId,
    IdReference? Person,
    IdReference? CertificateFile);

public sealed record CertificateDto(Guid Id, string Code, string Name, string? Description, Guid PersonId,
    PersonSummaryDto? Person, FileDescriptionDto? CertificateFile, bool Voided, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt) : AuditDto;

public sealed record CertificateSearchRequest : SearchPageRequest
{
    public string? Code { get; init; }
    public Guid? PersonId { get; init; }
}
