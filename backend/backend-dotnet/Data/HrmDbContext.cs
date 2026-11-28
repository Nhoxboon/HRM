using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace backend_dotnet.Data;

// DbContext: cấu hình cách EF Core ánh xạ Entity sang schema PostgreSQL.
public sealed class HrmDbContext(DbContextOptions<HrmDbContext> options, IHttpContextAccessor http) : DbContext(options)
{
    public const string Schema = "hrm";
    public const string DepartmentCodeIndex = "ux_departments_code";

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<SystemConfig> SystemConfigs => Set<SystemConfig>();
    public DbSet<StoredFile> Files => Set<StoredFile>();
    public DbSet<Person> Persons => Set<Person>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<StaffLabourAgreement> LabourAgreements => Set<StaffLabourAgreement>();
    public DbSet<RecruitmentRequest> RecruitmentRequests => Set<RecruitmentRequest>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<StaffWorkSchedule> StaffWorkSchedules => Set<StaffWorkSchedule>();
    public DbSet<FaceRegistration> FaceRegistrations => Set<FaceRegistration>();
    public DbSet<AiAttendanceReceipt> AiAttendanceReceipts => Set<AiAttendanceReceipt>();
    public DbSet<FaceApprovalOutbox> FaceApprovalOutbox => Set<FaceApprovalOutbox>();
    public DbSet<SalaryTemplate> SalaryTemplates => Set<SalaryTemplate>();
    public DbSet<SalaryTemplateItem> SalaryTemplateItems => Set<SalaryTemplateItem>();
    public DbSet<SalaryPeriod> SalaryPeriods => Set<SalaryPeriod>();
    public DbSet<SalaryResult> SalaryResults => Set<SalaryResult>();
    public DbSet<SalaryResultItem> SalaryResultItems => Set<SalaryResultItem>();
    public DbSet<SalaryResultItemDetail> SalaryResultItemDetails => Set<SalaryResultItemDetail>();
    public DbSet<SalaryEmailOutbox> SalaryEmailOutbox => Set<SalaryEmailOutbox>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        AccountModel.Configure(modelBuilder);
        PersonnelModel.Configure(modelBuilder);
        var departments = modelBuilder.Entity<Department>();
        departments.ToTable("departments");
        departments.HasKey(department => department.Id);
        departments.Property(department => department.Id).HasColumnName("id");
        departments.Property(department => department.Code).HasColumnName("code").HasMaxLength(255);
        departments.Property(department => department.Name).HasColumnName("name").HasMaxLength(255);
        departments.Property(department => department.Description).HasColumnName("description").HasMaxLength(255);
        departments.Property(department => department.ParentId).HasColumnName("parent_id");
        departments.Property(department => department.Voided).HasColumnName("voided");
        departments.Property(department => department.CreatedAt).HasColumnName("created_at");
        departments.Property(department => department.UpdatedAt).HasColumnName("updated_at");
        departments.HasIndex(department => department.Code).IsUnique().HasDatabaseName(DepartmentCodeIndex);
        departments.HasOne<Department>().WithMany().HasForeignKey(department => department.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        // ID và thời gian cố định để tạo migration nhiều lần vẫn ra cùng một mẫu dữ liệu.
        var createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var operationsId = Guid.Parse("98fff071-d9bb-4d2a-9398-1684558d3481");
        var hrDepartmentId = Guid.Parse("27954a5c-a433-4841-b18f-cd0655ea2e1e");
        var itDepartmentId = Guid.Parse("9fe6ef18-4d2f-4464-8f49-9965c868a2bf");
        departments.HasData(
            new Department
            {
                Id = operationsId, Code = "OPS", Name = "Khối Vận hành",
                CreatedAt = createdAt, UpdatedAt = createdAt
            },
            new Department
            {
                Id = hrDepartmentId,
                Code = "HR", Name = "Phòng Nhân sự", ParentId = operationsId,
                CreatedAt = createdAt, UpdatedAt = createdAt
            },
            new Department
            {
                Id = itDepartmentId,
                Code = "IT", Name = "Phòng Công nghệ", ParentId = operationsId,
                CreatedAt = createdAt, UpdatedAt = createdAt
            });
        CatalogModel.Configure(modelBuilder, hrDepartmentId, itDepartmentId, createdAt);
        EmploymentModel.Configure(modelBuilder, createdAt);
        RecruitmentModel.Configure(modelBuilder, createdAt);
        WorkScheduleModel.Configure(modelBuilder, createdAt);
        AiAttendanceModel.Configure(modelBuilder);
        PayrollModel.Configure(modelBuilder, createdAt);

        foreach (var entity in modelBuilder.Model.GetEntityTypes()
                     .Where(entity => typeof(AuditedEntity).IsAssignableFrom(entity.ClrType)))
        {
            var audit = modelBuilder.Entity(entity.ClrType);
            audit.Property<string>(nameof(AuditedEntity.CreatedBy)).HasColumnName("created_by").HasMaxLength(255)
                .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
            audit.Property<string>(nameof(AuditedEntity.UpdatedBy)).HasColumnName("updated_by").HasMaxLength(255);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampAuditActors();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampAuditActors();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void StampAuditActors()
    {
        var identity = http.HttpContext?.User.Identity;
        var actor = (identity?.IsAuthenticated == true ? identity.Name : null) ?? AuditedEntity.SystemActor;

        // ChangeTracker biết thao tác nào sẽ ghi xuống PostgreSQL. DTO của client không chứa hai trường này.
        foreach (var entry in ChangeTracker.Entries<AuditedEntity>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedBy = entry.Entity.UpdatedBy = actor;
            else if (entry.State == EntityState.Modified && !IsLoginTimestampOnly(entry))
                entry.Property(item => item.UpdatedBy).CurrentValue = actor;
        }
    }

    private static bool IsLoginTimestampOnly(EntityEntry<AuditedEntity> entry) =>
        entry.Entity is AppUser && entry.Properties.All(property =>
            !property.IsModified || property.Metadata.Name == nameof(AppUser.LastLoginTime));
}
