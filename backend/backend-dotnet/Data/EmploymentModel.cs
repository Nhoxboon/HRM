using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

internal static class EmploymentModel
{
    public const string StaffCodeIndex = "ux_staff_code";
    public const string AgreementNumberIndex = "ux_labour_agreements_number";

    public static void Configure(ModelBuilder model, DateTimeOffset seedDate)
    {
        var staff = model.Entity<Staff>();
        staff.ToTable("staff");
        staff.Property(item => item.Id).ValueGeneratedNever();
        staff.HasOne(item => item.Person).WithOne(item => item.Staff)
            .HasForeignKey<Staff>(item => item.Id).OnDelete(DeleteBehavior.Restrict);
        staff.Property(item => item.StaffCode).HasMaxLength(255);
        staff.HasIndex(item => item.StaffCode).IsUnique().HasDatabaseName(StaffCodeIndex);

        model.Entity<Position>().HasOne(item => item.Staff).WithMany(item => item.Positions)
            .HasForeignKey(item => item.StaffId).OnDelete(DeleteBehavior.Restrict);

        var agreements = model.Entity<StaffLabourAgreement>();
        agreements.ToTable("staff_labour_agreements");
        agreements.HasOne(item => item.Staff).WithMany(item => item.Agreements)
            .HasForeignKey(item => item.StaffId).OnDelete(DeleteBehavior.Restrict);
        agreements.Property(item => item.LabourAgreementNumber).HasMaxLength(255);
        agreements.HasIndex(item => item.LabourAgreementNumber).IsUnique().HasDatabaseName(AgreementNumberIndex);
        agreements.Property(item => item.Salary).HasPrecision(19, 2);
        agreements.Property(item => item.WorkingHour).HasPrecision(5, 2);
        agreements.Property(item => item.WorkingHourWeekMin).HasPrecision(5, 2);

        staff.HasData(
            new Staff { Id = PersonnelModel.DemoEmployee, StaffCode = "NV-DEMO-01", StaffPhase = 1,
                SalaryTemplateId = PayrollModel.DemoTemplate, CreatedAt = seedDate, UpdatedAt = seedDate },
            new Staff { Id = PersonnelModel.DemoHr, StaffCode = "NV-DEMO-02", StaffPhase = 1, CreatedAt = seedDate, UpdatedAt = seedDate });
        agreements.HasData(new StaffLabourAgreement
        {
            Id = Guid.Parse("7dfb01cb-f998-421d-90ac-6246487f0701"),
            StaffId = PersonnelModel.DemoEmployee, LabourAgreementNumber = "HD-DEMO-01",
            ContractType = 5, AgreementStatus = 2, StartDate = new DateOnly(2026, 1, 1),
            SignedDate = new DateOnly(2025, 12, 31), WorkingHour = 8m, WorkingHourWeekMin = 40m,
            Salary = 15_000_000m, CreatedAt = seedDate, UpdatedAt = seedDate
        });
    }
}
