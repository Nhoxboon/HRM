namespace backend_dotnet.Entities;

public abstract class AuditedEntity
{
    public const string SystemActor = "SYSTEM";

    public string? CreatedBy { get; internal set; }
    public string? UpdatedBy { get; internal set; }
}
