using System.ComponentModel.DataAnnotations;

namespace backend_dotnet.Contracts;

public sealed record FaceRegistrationSearchRequest : SearchPageRequest
{
    public Guid? PersonId { get; init; }
    public bool? IsActive { get; init; }
    public bool? Active { get; init; }
    public string? ModelVersion { get; init; }
}

public sealed record CreateManualFaceRegistrationRequest(IdReference? Person, IdReference? ImageUrl,
    bool? IsActive, bool? Active, [StringLength(100)] string? ModelVersion, [StringLength(10)] string? Angle);

public sealed record UpdateFaceRegistrationRequest(IdReference? Person, bool? IsActive,
    [StringLength(100)] string? ModelVersion, IdReference? ImageUrl = null,
    [StringLength(10)] string? Angle = null, bool? Active = null);

public sealed record FaceImageDto(Guid Id, string Url);

public sealed record FaceRegistrationDto(Guid Id, Guid? AiEmbeddingId, Guid PersonId,
    PersonSummaryDto Person, FaceImageDto? ImageUrl, string Angle, string ModelVersion,
    bool Active, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt) : AuditDto;

internal sealed record FaceRegistrationEvent(Guid AiEmbeddingId, string? Username,
    string? ImageObjectKey, string? Angle, string? ModelVersion);

internal sealed record AiAttendanceEvent(Guid StaffId, string? Username, int? ShiftWorkType);

internal sealed record FaceApprovalEvent(Guid AiEmbeddingId, Guid BackendId, bool IsActive, string ApprovedBy);
