namespace backend_dotnet.Entities;

// HR lưu metadata ảnh. FastAPI quản lý vector khuôn mặt trong schema ai.
public sealed class FaceRegistration : AuditedEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? AiEmbeddingId { get; init; }
    public Guid PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public Guid? ManualImageId { get; set; }
    public StoredFile? ManualImage { get; set; }
    public string ObjectKey { get; init; } = "";
    public string Angle { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public bool Active { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AiAttendanceReceipt
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StaffId { get; init; }
    public string? EventKey { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
}

public sealed class FaceApprovalOutbox
{
    public long Id { get; init; }
    public Guid FaceRegistrationId { get; init; }
    public FaceRegistration FaceRegistration { get; init; } = null!;
    public bool IsActive { get; init; }
    public string ApprovedBy { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? PublishedAt { get; set; }
}
