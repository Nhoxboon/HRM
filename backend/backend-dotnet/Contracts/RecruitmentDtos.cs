using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace backend_dotnet.Contracts;

public sealed record CatalogOptionDto(Guid Id, string Name);

public sealed record SaveRecruitmentRequest(
    [Required, StringLength(255)] string Code,
    [Required, StringLength(255, MinimumLength = 2)] string Name,
    [Required] DateOnly? ProposalDate,
    [Required, StringLength(10_000, MinimumLength = 10)] string Request,
    Guid? PositionId,
    IdReference? Position,
    Guid? ProposerId,
    IdReference? Proposer,
    [StringLength(10_000)] string? Description);

public sealed record RecruitmentRequestDto(Guid Id, string Code, string Name, DateOnly ProposalDate, string Request,
    Guid PositionId, CatalogOptionDto Position, Guid ProposerId, PositionStaffDto Proposer, string? Description,
    bool Voided, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;

public sealed record RecruitmentSearchRequest : SearchPageRequest
{
    public Guid? PositionId { get; init; }
    public Guid? ProposerId { get; init; }
}

// Input công khai có các trường mà chính ứng viên được sửa.
public record CandidateApplicationRequest : PersonFields
{
    public Guid? PositionId { get; init; }
    public IdReference? Position { get; init; }
    public Guid? RecruitmentRequestId { get; init; }
    public IdReference? RecruitmentRequest { get; init; }
    public Guid? CvFileId { get; init; }
    public IdReference? CvFile { get; init; }
    [Range(typeof(decimal), "0", "99999999999999999.99")] public decimal? DesiredPay { get; init; }
    [StringLength(10_000)] public string? WorkExperience { get; init; }
    [JsonConverter(typeof(OptionalCalendarDateConverter))] public DateOnly? PossibleWorkingDate { get; init; }
}

public sealed record SaveCandidateRequest : CandidateApplicationRequest
{
    [Required, StringLength(255)] public string CandidateCode { get; init; } = "";
    [Required] public DateOnly? SubmissionDate { get; init; }
    [JsonConverter(typeof(OptionalCalendarDateConverter))] public DateOnly? InterviewDate { get; init; }
    [JsonConverter(typeof(OptionalCalendarDateConverter))] public DateOnly? OnboardDate { get; init; }
    [Range(0, 4)] public int? CandidateStatus { get; init; }
    public Guid? IntroducerId { get; init; }
    public IdReference? Introducer { get; init; }
    public Guid? StaffId { get; init; }
    public IdReference? Staff { get; init; }
}

public sealed record CandidateCvDto(Guid Id, string Name, string ContentType);

public sealed record CandidateRecruitmentDto(Guid Id, string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Description,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Request);

public record CandidateApplicationDto : PersonDto
{
    public string CandidateCode { get; init; } = "";
    public Guid PositionId { get; init; }
    public CatalogOptionDto Position { get; init; } = null!;
    public Guid? RecruitmentRequestId { get; init; }
    public CandidateRecruitmentDto? RecruitmentRequest { get; init; }
    public DateOnly SubmissionDate { get; init; }
    public DateOnly? PossibleWorkingDate { get; init; }
    public decimal? DesiredPay { get; init; }
    public string? WorkExperience { get; init; }
    public CandidateCvDto? CvFile { get; init; }
}

public sealed record CandidateDto : CandidateApplicationDto
{
    public DateOnly? InterviewDate { get; init; }
    public DateOnly? OnboardDate { get; init; }
    public int CandidateStatus { get; init; }
    public Guid? IntroducerId { get; init; }
    public PositionStaffDto? Introducer { get; init; }
    public Guid? StaffId { get; init; }
    public decimal? Score { get; init; }
}

public sealed record CandidateSearchRequest : SearchPageRequest
{
    public string? CandidateCode { get; init; }
    public int? CandidateStatus { get; init; }
    public Guid? PositionId { get; init; }
    public Guid? IntroducerId { get; init; }
    public Guid? RecruitmentRequestId { get; init; }
    public string? PersonName { get; init; }
    public string? PersonEmail { get; init; }
    public string? PersonPhone { get; init; }
}

public sealed record CandidateScoreRequest([Required, Range(typeof(decimal), "0", "100")] decimal? Score);

public sealed record VerifyCandidateRequest([Required, StringLength(255)] string CandidateCode,
    [Required, StringLength(255)] string PhoneNumber);
