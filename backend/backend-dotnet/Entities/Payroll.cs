namespace backend_dotnet.Entities;

public interface IPayrollRecord
{
    Guid Id { get; }
    bool Voided { get; set; }
    DateTimeOffset CreatedAt { get; }
    DateTimeOffset UpdatedAt { get; set; }
}

public enum SalaryItemType { Fixed = 1, Formula = 2, System = 3 }
public enum SalaryPeriodStatus { Draft = 1, Approved = 2, Finalized = 3 }

public sealed class SalaryTemplate : AuditedEntity, IPayrollRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SalaryTemplateItem : AuditedEntity, IPayrollRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid SalaryTemplateId { get; set; }
    public SalaryTemplate SalaryTemplate { get; set; } = null!;
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int DisplayOrder { get; set; }
    public SalaryItemType SalaryItemType { get; set; }
    public decimal? DefaultAmount { get; set; }
    public string? Formula { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SalaryPeriod : AuditedEntity, IPayrollRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public SalaryPeriodStatus SalaryPeriodStatus { get; set; }
    public decimal? EstimatedWorkingDays { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SalaryResult : AuditedEntity, IPayrollRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid SalaryPeriodId { get; set; }
    public SalaryPeriod SalaryPeriod { get; set; } = null!;
    public Guid SalaryTemplateId { get; set; }
    public SalaryTemplate SalaryTemplate { get; set; } = null!;
    public string Name { get; set; } = "";
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SalaryResultItem : AuditedEntity, IPayrollRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid SalaryResultId { get; set; }
    public SalaryResult SalaryResult { get; set; } = null!;
    public Guid StaffId { get; set; }
    public Staff Staff { get; set; } = null!;
    public List<SalaryResultItemDetail> Details { get; } = [];
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SalaryResultItemDetail : AuditedEntity, IPayrollRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid SalaryResultItemId { get; set; }
    public SalaryResultItem SalaryResultItem { get; set; } = null!;
    public Guid SalaryTemplateItemId { get; set; }
    public SalaryTemplateItem SalaryTemplateItem { get; set; } = null!;
    // Lưu lại tên, mã và thứ tự lúc tính để sửa mẫu không đổi bảng lương đã lưu.
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int DisplayOrder { get; set; }
    public SalaryItemType SalaryItemType { get; set; }
    public decimal Value { get; set; }
    public bool Voided { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SalaryEmailOutbox
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Recipient { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    public int Attempts { get; set; }
}
