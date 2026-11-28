namespace backend_dotnet.Entities;

public sealed class RecruitmentRequest : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public DateOnly ProposalDate { get; set; }
    public string Request { get; set; } = "";
    public string? Description { get; set; }
    public Guid ProposerId { get; set; }
    public Staff Proposer { get; set; } = null!;
    public Guid PositionId { get; set; }
    public Position Position { get; set; } = null!;
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

// Dùng chung khóa với Person như Staff. PublicAccessId là mã riêng cho trang /apply.
public sealed class Candidate : AuditedEntity
{
    public Guid Id { get; init; }
    public Person Person { get; init; } = null!;
    public Guid? PublicAccessId { get; init; }
    public string CandidateCode { get; set; } = "";
    public Guid PositionId { get; set; }
    public Position Position { get; set; } = null!;
    public Guid? RecruitmentRequestId { get; set; }
    public RecruitmentRequest? RecruitmentRequest { get; set; }
    public Guid? IntroducerId { get; set; }
    public Staff? Introducer { get; set; }
    public Guid? StaffId { get; set; }
    public Staff? Staff { get; set; }
    public Guid? CvFileId { get; set; }
    public StoredFile? CvFile { get; set; }
    public DateOnly SubmissionDate { get; set; }
    public DateOnly? InterviewDate { get; set; }
    public DateOnly? PossibleWorkingDate { get; set; }
    public DateOnly? OnboardDate { get; set; }
    public decimal? DesiredPay { get; set; }
    public string? WorkExperience { get; set; }
    public int CandidateStatus { get; set; }
    public decimal? Score { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
