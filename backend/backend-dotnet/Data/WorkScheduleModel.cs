using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

internal static class WorkScheduleModel
{
    public const string ActiveScheduleIndex = "ux_staff_work_schedules_staff_date_active";

    public static void Configure(ModelBuilder model, DateTimeOffset seedDate)
    {
        var schedules = model.Entity<StaffWorkSchedule>();
        schedules.ToTable("staff_work_schedules", table =>
        {
            table.HasCheckConstraint("ck_work_schedules_check_times",
                """ "CheckOut" IS NULL OR ("CheckIn" IS NOT NULL AND "CheckOut" >= "CheckIn") """);
            table.HasCheckConstraint("ck_work_schedules_shift_values",
                """ "ShiftWorkType" BETWEEN 1 AND 3 AND "ShiftWorkStatus" BETWEEN 1 AND 7 """);
            table.HasCheckConstraint("ck_work_schedules_leave_times",
                """ "ShiftWorkStatus" <> 7 OR ("CheckIn" IS NULL AND "CheckOut" IS NULL) """);
        });
        schedules.Property(item => item.AttendanceNote).HasMaxLength(500);
        schedules.HasOne(item => item.Staff).WithMany().HasForeignKey(item => item.StaffId).OnDelete(DeleteBehavior.Restrict);
        schedules.HasOne(item => item.Coordinator).WithMany().HasForeignKey(item => item.CoordinatorId)
            .OnDelete(DeleteBehavior.Restrict);
        // Một nhân viên có một ca hoạt động mỗi ngày. Xóa mềm cho phép tạo lại ngày đó.
        schedules.HasIndex(item => new { item.StaffId, item.WorkingDate }).IsUnique()
            .HasFilter("""NOT "Voided" """).HasDatabaseName(ActiveScheduleIndex);
        schedules.HasIndex(item => item.WorkingDate);
        schedules.Property(item => item.Voided).IsConcurrencyToken();
        schedules.Property(item => item.IsLocked).IsConcurrencyToken();
        schedules.Property(item => item.UpdatedAt).IsConcurrencyToken();

        schedules.HasData(
            new StaffWorkSchedule
            {
                Id = Guid.Parse("721da963-62c9-4f56-88d2-94da5e530901"), StaffId = PersonnelModel.DemoEmployee,
                CoordinatorId = PersonnelModel.DemoHr, WorkingDate = new DateOnly(2026, 12, 1),
                ShiftWorkType = ShiftWorkType.Morning, ShiftWorkStatus = ShiftWorkStatus.WorkedFullHours,
                CheckIn = new DateTimeOffset(2026, 12, 1, 1, 30, 0, TimeSpan.Zero),
                CheckOut = new DateTimeOffset(2026, 12, 1, 5, 0, 0, TimeSpan.Zero),
                CreatedAt = seedDate, UpdatedAt = seedDate
            },
            new StaffWorkSchedule
            {
                Id = Guid.Parse("721da963-62c9-4f56-88d2-94da5e530902"), StaffId = PersonnelModel.DemoEmployee,
                CoordinatorId = PersonnelModel.DemoHr, WorkingDate = new DateOnly(2026, 12, 2),
                ShiftWorkType = ShiftWorkType.FullDay, ShiftWorkStatus = ShiftWorkStatus.WorkedFullHours,
                CheckIn = new DateTimeOffset(2026, 12, 2, 1, 30, 0, TimeSpan.Zero),
                CheckOut = new DateTimeOffset(2026, 12, 2, 10, 30, 0, TimeSpan.Zero),
                CreatedAt = seedDate, UpdatedAt = seedDate
            },
            new StaffWorkSchedule
            {
                Id = Guid.Parse("721da963-62c9-4f56-88d2-94da5e530903"), StaffId = PersonnelModel.DemoHr,
                WorkingDate = new DateOnly(2026, 12, 2), ShiftWorkType = ShiftWorkType.Afternoon,
                CreatedAt = seedDate, UpdatedAt = seedDate
            });
    }
}
