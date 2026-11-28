using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

internal static class RecruitmentModel
{
    public const string RequestCodeIndex = "ux_recruitment_requests_code";
    public const string CandidateCodeIndex = "ux_candidates_code";
    public const string CandidateCvIndex = "ux_candidates_cv";

    public static void Configure(ModelBuilder model, DateTimeOffset seedDate)
    {
        var requests = model.Entity<RecruitmentRequest>();
        requests.ToTable("recruitment_requests");
        requests.Property(item => item.Code).HasMaxLength(255);
        requests.Property(item => item.Name).HasMaxLength(255);
        requests.Property(item => item.Request).HasMaxLength(10_000);
        requests.Property(item => item.Description).HasMaxLength(10_000);
        requests.HasIndex(item => item.Code).IsUnique().HasDatabaseName(RequestCodeIndex);
        requests.HasOne(item => item.Position).WithMany().HasForeignKey(item => item.PositionId).OnDelete(DeleteBehavior.Restrict);
        requests.HasOne(item => item.Proposer).WithMany().HasForeignKey(item => item.ProposerId).OnDelete(DeleteBehavior.Restrict);

        var candidates = model.Entity<Candidate>();
        candidates.ToTable("candidates");
        candidates.Property(item => item.Id).ValueGeneratedNever();
        candidates.Property(item => item.CandidateCode).HasMaxLength(255);
        candidates.Property(item => item.WorkExperience).HasMaxLength(10_000);
        candidates.Property(item => item.DesiredPay).HasPrecision(19, 2);
        candidates.Property(item => item.Score).HasPrecision(5, 2);
        candidates.Property(item => item.Voided).IsConcurrencyToken();
        candidates.HasIndex(item => item.CandidateCode).IsUnique().HasDatabaseName(CandidateCodeIndex);
        candidates.HasIndex(item => item.PublicAccessId).IsUnique();
        candidates.HasIndex(item => item.CvFileId).IsUnique().HasDatabaseName(CandidateCvIndex);
        candidates.HasOne(item => item.Person).WithOne().HasForeignKey<Candidate>(item => item.Id).OnDelete(DeleteBehavior.Restrict);
        candidates.HasOne(item => item.Position).WithMany().HasForeignKey(item => item.PositionId).OnDelete(DeleteBehavior.Restrict);
        candidates.HasOne(item => item.RecruitmentRequest).WithMany().HasForeignKey(item => item.RecruitmentRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        candidates.HasOne(item => item.Introducer).WithMany().HasForeignKey(item => item.IntroducerId).OnDelete(DeleteBehavior.Restrict);
        candidates.HasOne(item => item.Staff).WithMany().HasForeignKey(item => item.StaffId).OnDelete(DeleteBehavior.Restrict);
        candidates.HasOne(item => item.CvFile).WithOne().HasForeignKey<Candidate>(item => item.CvFileId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<StoredFile>().HasIndex(item => item.CvAccessId).IsUnique();

        var requestId = Guid.Parse("bd44a88b-85c5-4656-bae8-5497a31f0801");
        var candidateId = Guid.Parse("bd44a88b-85c5-4656-bae8-5497a31f0802");
        var engineerPositionId = Guid.Parse("9f0bd5b1-6c97-45e4-9b48-d403787bfc01");
        requests.HasData(new RecruitmentRequest
        {
            Id = requestId, Code = "REQ-DEMO-01", Name = "Tuyển kỹ sư phần mềm Demo",
            PositionId = engineerPositionId, ProposerId = PersonnelModel.DemoHr,
            ProposalDate = new DateOnly(2026, 1, 1), Request = "Ứng viên có thể trình bày một dự án phần mềm đã thực hiện.",
            CreatedAt = seedDate, UpdatedAt = seedDate
        });
        model.Entity<Person>().HasData(new Person
        {
            Id = candidateId, DisplayName = "Ứng viên Demo", FirstName = "Demo", LastName = "Ứng viên",
            PhoneNumber = "0000000000", Email = "candidate-demo@example.invalid", CreatedAt = seedDate, UpdatedAt = seedDate
        });
        candidates.HasData(new Candidate
        {
            Id = candidateId, CandidateCode = "CAND-DEMO-01", PositionId = engineerPositionId,
            RecruitmentRequestId = requestId, SubmissionDate = new DateOnly(2026, 1, 2),
            CreatedAt = seedDate, UpdatedAt = seedDate
        });
    }
}
