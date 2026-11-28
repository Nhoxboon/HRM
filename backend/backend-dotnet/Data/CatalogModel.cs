using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

internal static class CatalogModel
{
    public const string PositionCodeIndex = "ux_positions_code";
    public const string ConfigCodeIndex = "ux_system_configs_code";
    public const string ConfigKeyIndex = "ux_system_configs_key";

    public static void Configure(ModelBuilder model, Guid hrDepartmentId, Guid itDepartmentId, DateTimeOffset seedDate)
    {
        var positions = model.Entity<Position>();
        positions.ToTable("positions");
        positions.Property(item => item.Code).HasMaxLength(255);
        positions.Property(item => item.Name).HasMaxLength(255);
        positions.Property(item => item.Description).HasMaxLength(255);
        positions.HasIndex(item => item.Code).IsUnique().HasDatabaseName(PositionCodeIndex);
        positions.HasOne(item => item.Department).WithMany(department => department.Positions)
            .HasForeignKey(item => item.DepartmentId).OnDelete(DeleteBehavior.Restrict);

        var configs = model.Entity<SystemConfig>();
        configs.ToTable("system_configs");
        configs.Property(item => item.Code).HasMaxLength(255);
        configs.Property(item => item.Name).HasMaxLength(255);
        configs.Property(item => item.Description).HasMaxLength(255);
        configs.Property(item => item.ConfigKey).HasMaxLength(255);
        configs.Property(item => item.ConfigValue).HasMaxLength(2222);
        configs.Property(item => item.Note).HasMaxLength(2222);
        configs.HasIndex(item => item.Code).IsUnique().HasDatabaseName(ConfigCodeIndex);
        configs.HasIndex(item => item.ConfigKey).IsUnique().HasDatabaseName(ConfigKeyIndex);

        positions.HasData(
            new Position
            {
                Id = Guid.Parse("9f0bd5b1-6c97-45e4-9b48-d403787bfc01"), Code = "POS-DEV", Name = "Kỹ sư phần mềm",
                DepartmentId = itDepartmentId, StaffId = PersonnelModel.DemoEmployee,
                IsMain = true, CreatedAt = seedDate, UpdatedAt = seedDate
            },
            new Position
            {
                Id = Guid.Parse("9f0bd5b1-6c97-45e4-9b48-d403787bfc02"), Code = "POS-HR", Name = "Chuyên viên nhân sự",
                DepartmentId = hrDepartmentId, CreatedAt = seedDate, UpdatedAt = seedDate
            });
        configs.HasData(
            new SystemConfig
            {
                Id = Guid.Parse("0a3913a9-4a15-4404-b9c6-3a57515a4101"), Code = "CFG-SAMPLE-NAME",
                Name = "Tên hiển thị hệ thống", ConfigKey = "DEMO_SYSTEM_NAME", ConfigValue = "HRM-AI", ConfigType = 1,
                CreatedAt = seedDate, UpdatedAt = seedDate
            },
            new SystemConfig
            {
                Id = Guid.Parse("0a3913a9-4a15-4404-b9c6-3a57515a4102"), Code = "CFG-SAMPLE-ZONE",
                Name = "Múi giờ hiển thị", ConfigKey = "DEMO_DISPLAY_TIME_ZONE", ConfigValue = "Asia/Ho_Chi_Minh",
                ConfigType = 3, CreatedAt = seedDate, UpdatedAt = seedDate
            });
    }
}
