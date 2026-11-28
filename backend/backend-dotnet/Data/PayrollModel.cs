using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace backend_dotnet.Data;

internal static class PayrollModel
{
    public static readonly Guid DemoTemplate = Guid.Parse("8e9b4353-90d2-4a78-a34a-7735c64d1101");
    public static readonly Guid DemoPeriod = Guid.Parse("8e9b4353-90d2-4a78-a34a-7735c64d1102");
    public const string TemplateCodeIndex = "ux_salary_templates_code";
    public const string PeriodCodeIndex = "ux_salary_periods_code";
    public const string TemplateItemCodeIndex = "ux_salary_template_items_code";
    public const string ResultIndex = "ux_salary_results_period_template";
    public const string ResultItemIndex = "ux_salary_result_items_staff";
    public const string DetailIndex = "ux_salary_result_details_template_item";
    private const string Active = "NOT \"Voided\"";

    public static void Configure(ModelBuilder model, DateTimeOffset seedDate)
    {
        var template = ConfigureRecord<SalaryTemplate>(model, "salary_templates");
        template.Property(item => item.Code).HasMaxLength(100);
        template.Property(item => item.Name).HasMaxLength(255);
        template.Property(item => item.Description).HasMaxLength(2000);
        template.HasIndex(item => item.Code).IsUnique().HasFilter(Active).HasDatabaseName(TemplateCodeIndex);
        model.Entity<Staff>().HasOne(item => item.SalaryTemplate).WithMany()
            .HasForeignKey(item => item.SalaryTemplateId).OnDelete(DeleteBehavior.Restrict);

        var templateItem = ConfigureRecord<SalaryTemplateItem>(model, "salary_template_items");
        templateItem.Property(item => item.Code).HasMaxLength(100);
        templateItem.Property(item => item.Name).HasMaxLength(255);
        templateItem.Property(item => item.Formula).HasMaxLength(512);
        templateItem.Property(item => item.DefaultAmount).HasPrecision(19, 2);
        templateItem.HasOne(item => item.SalaryTemplate).WithMany()
            .HasForeignKey(item => item.SalaryTemplateId).OnDelete(DeleteBehavior.Restrict);
        templateItem.HasIndex(item => new { item.SalaryTemplateId, item.Code }).IsUnique()
            .HasFilter(Active).HasDatabaseName(TemplateItemCodeIndex);

        var period = ConfigureRecord<SalaryPeriod>(model, "salary_periods");
        period.Property(item => item.Code).HasMaxLength(100);
        period.Property(item => item.Name).HasMaxLength(255);
        period.Property(item => item.Description).HasMaxLength(2000);
        period.Property(item => item.EstimatedWorkingDays).HasPrecision(7, 2);
        period.HasIndex(item => item.Code).IsUnique().HasFilter(Active).HasDatabaseName(PeriodCodeIndex);
        period.ToTable(table => table.HasCheckConstraint("ck_salary_period_dates", "\"StartDate\" <= \"EndDate\""));

        var result = ConfigureRecord<SalaryResult>(model, "salary_results");
        result.Property(item => item.Name).HasMaxLength(255);
        result.HasOne(item => item.SalaryPeriod).WithMany()
            .HasForeignKey(item => item.SalaryPeriodId).OnDelete(DeleteBehavior.Restrict);
        result.HasOne(item => item.SalaryTemplate).WithMany()
            .HasForeignKey(item => item.SalaryTemplateId).OnDelete(DeleteBehavior.Restrict);
        result.HasIndex(item => new { item.SalaryPeriodId, item.SalaryTemplateId }).IsUnique()
            .HasFilter(Active).HasDatabaseName(ResultIndex);

        var resultItem = ConfigureRecord<SalaryResultItem>(model, "salary_result_items");
        resultItem.HasOne(item => item.SalaryResult).WithMany()
            .HasForeignKey(item => item.SalaryResultId).OnDelete(DeleteBehavior.Restrict);
        resultItem.HasOne(item => item.Staff).WithMany()
            .HasForeignKey(item => item.StaffId).OnDelete(DeleteBehavior.Restrict);
        resultItem.HasIndex(item => new { item.SalaryResultId, item.StaffId }).IsUnique()
            .HasFilter(Active).HasDatabaseName(ResultItemIndex);

        var detail = ConfigureRecord<SalaryResultItemDetail>(model, "salary_result_item_details");
        detail.HasOne(item => item.SalaryResultItem).WithMany(item => item.Details)
            .HasForeignKey(item => item.SalaryResultItemId).OnDelete(DeleteBehavior.Restrict);
        detail.HasOne(item => item.SalaryTemplateItem).WithMany()
            .HasForeignKey(item => item.SalaryTemplateItemId).OnDelete(DeleteBehavior.Restrict);
        detail.Property(item => item.Code).HasMaxLength(100);
        detail.Property(item => item.Name).HasMaxLength(255);
        detail.Property(item => item.Value).HasPrecision(19, 2);
        detail.HasIndex(item => new { item.SalaryResultItemId, item.SalaryTemplateItemId }).IsUnique()
            .HasFilter(Active).HasDatabaseName(DetailIndex);

        var mail = model.Entity<SalaryEmailOutbox>();
        mail.ToTable("salary_email_outbox");
        mail.Property(item => item.Recipient).HasMaxLength(320);
        mail.Property(item => item.Subject).HasMaxLength(255);
        mail.HasIndex(item => new { item.NextAttemptAt, item.Id })
            .HasFilter("\"SentAt\" IS NULL AND \"FailedAt\" IS NULL");

        template.HasData(new SalaryTemplate
        {
            Id = DemoTemplate, Code = "LUONG-DEMO", Name = "Mẫu lương theo ngày công",
            CreatedAt = seedDate, UpdatedAt = seedDate
        });
        period.HasData(new SalaryPeriod
        {
            Id = DemoPeriod, Code = "KL-DEMO-2026-12", Name = "Kỳ lương mẫu 12/2026",
            StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 31),
            EstimatedWorkingDays = 22m, SalaryPeriodStatus = SalaryPeriodStatus.Draft,
            CreatedAt = seedDate, UpdatedAt = seedDate
        });
        templateItem.HasData(
            SeedItem(1, "LUONG_CO_BAN", "Lương cơ bản", SalaryItemType.System),
            SeedItem(2, "SO_NGAY_CONG_THUC_TE", "Số ngày công thực tế", SalaryItemType.System),
            SeedItem(3, "SO_NGAY_CONG_TIEU_CHUAN", "Số ngày công tiêu chuẩn", SalaryItemType.System),
            SeedItem(4, "TONG_THU_NHAP", "Tổng thu nhập", SalaryItemType.Formula,
                "LUONG_CO_BAN * SO_NGAY_CONG_THUC_TE / SO_NGAY_CONG_TIEU_CHUAN"));

        SalaryTemplateItem SeedItem(int order, string code, string name, SalaryItemType type, string? formula = null) =>
            new()
            {
                Id = Guid.Parse($"8e9b4353-90d2-4a78-a34a-7735c64d111{order}"), SalaryTemplateId = DemoTemplate,
                Code = code, Name = name, DisplayOrder = order, SalaryItemType = type, Formula = formula,
                CreatedAt = seedDate, UpdatedAt = seedDate
            };
    }

    private static EntityTypeBuilder<T> ConfigureRecord<T>(ModelBuilder model, string table) where T : class, IPayrollRecord
    {
        var entity = model.Entity<T>();
        entity.ToTable(table);
        entity.Property<uint>("Version").IsRowVersion();
        return entity;
    }
}
