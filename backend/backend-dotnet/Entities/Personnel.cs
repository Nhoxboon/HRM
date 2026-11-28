namespace backend_dotnet.Entities;

// PostgreSQL giữ metadata. ObjectKey trỏ tới bytes trong bucket MinIO.
public sealed class StoredFile : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? OwnerUserId { get; init; }
    public Guid? CvAccessId { get; set; }
    public DateTimeOffset? PublicCvPendingUntil { get; set; }
    public required string ObjectKey { get; init; }
    public required string Name { get; init; }
    public required string ContentType { get; init; }
    public required string Extension { get; init; }
    public long ContentSize { get; init; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Person : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string DisplayName { get; set; } = "";
    public DateOnly? BirthDate { get; set; }
    public string? BirthPlace { get; set; }
    public int? Gender { get; set; }
    public string? PhoneNumber { get; set; }
    public string? IdNumber { get; set; }
    public string? IdNumberIssueBy { get; set; }
    public DateOnly? IdNumberIssueDate { get; set; }
    public string? Email { get; set; }
    public int? MaritalStatus { get; set; }
    public string? TaxCode { get; set; }
    public int? EducationLevel { get; set; }
    public double? Height { get; set; }
    public double? Weight { get; set; }
    public Guid? AvatarId { get; set; }
    public StoredFile? Avatar { get; set; }
    public List<Certificate> Certificates { get; } = [];
    public Staff? Staff { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Certificate : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public Guid? FileId { get; set; }
    public StoredFile? CertificateFile { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
