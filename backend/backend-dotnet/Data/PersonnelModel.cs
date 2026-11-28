using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

internal static class PersonnelModel
{
    public const string CertificateCodeIndex = "ux_certificates_code";
    public const string UserPersonIndex = "ux_users_person";

    public static readonly Guid DemoAdmin = Guid.Parse("7a411dec-1482-4ad5-89c0-f0abd24a0201");
    public static readonly Guid DemoManager = Guid.Parse("7a411dec-1482-4ad5-89c0-f0abd24a0202");
    public static readonly Guid DemoHr = Guid.Parse("7a411dec-1482-4ad5-89c0-f0abd24a0203");
    public static readonly Guid DemoEmployee = Guid.Parse("7a411dec-1482-4ad5-89c0-f0abd24a0204");

    public static void Configure(ModelBuilder model)
    {
        var files = model.Entity<StoredFile>();
        files.ToTable("file_descriptions");
        files.Property(item => item.ObjectKey).HasMaxLength(255);
        files.HasIndex(item => item.ObjectKey).IsUnique();
        files.Property(item => item.Name).HasMaxLength(255);
        files.Property(item => item.ContentType).HasMaxLength(100);
        files.Property(item => item.Extension).HasMaxLength(16);
        files.HasOne<AppUser>().WithMany().HasForeignKey(item => item.OwnerUserId).OnDelete(DeleteBehavior.Restrict);

        var persons = model.Entity<Person>();
        persons.ToTable("persons");
        persons.Property(item => item.DisplayName).HasMaxLength(255);
        persons.Property(item => item.FirstName).HasMaxLength(255);
        persons.Property(item => item.LastName).HasMaxLength(255);
        persons.Property(item => item.BirthPlace).HasMaxLength(255);
        persons.Property(item => item.PhoneNumber).HasMaxLength(255);
        persons.Property(item => item.IdNumber).HasMaxLength(255);
        persons.Property(item => item.IdNumberIssueBy).HasMaxLength(255);
        persons.Property(item => item.Email).HasMaxLength(255);
        persons.Property(item => item.TaxCode).HasMaxLength(255);
        persons.HasOne(item => item.Avatar).WithMany().HasForeignKey(item => item.AvatarId).OnDelete(DeleteBehavior.Restrict);

        var users = model.Entity<AppUser>();
        users.HasOne(item => item.Person).WithOne().HasForeignKey<AppUser>(item => item.PersonId)
            .OnDelete(DeleteBehavior.Restrict);
        users.HasIndex(item => item.PersonId).IsUnique().HasDatabaseName(UserPersonIndex);

        var certificates = model.Entity<Certificate>();
        certificates.ToTable("certificates");
        certificates.Property(item => item.Code).HasMaxLength(255);
        certificates.Property(item => item.Name).HasMaxLength(255);
        certificates.Property(item => item.Description).HasMaxLength(255);
        certificates.HasIndex(item => item.Code).IsUnique().HasDatabaseName(CertificateCodeIndex);
        certificates.HasOne(item => item.Person).WithMany(item => item.Certificates)
            .HasForeignKey(item => item.PersonId).OnDelete(DeleteBehavior.Restrict);
        certificates.HasOne(item => item.CertificateFile).WithMany()
            .HasForeignKey(item => item.FileId).OnDelete(DeleteBehavior.Restrict);

        // Seed dùng ID cố định và không cần tệp nhị phân để áp dụng migration.
        var date = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Person Profile(Guid id, string name, string email) => new()
        {
            Id = id, DisplayName = name, Email = email, CreatedAt = date, UpdatedAt = date
        };
        persons.HasData(
            Profile(DemoAdmin, "Quản trị viên Demo", "demo-admin@example.invalid"),
            Profile(DemoManager, "Quản lý Demo", "demo-manager@example.invalid"),
            Profile(DemoHr, "Nhân sự Demo", "demo-hr@example.invalid"),
            Profile(DemoEmployee, "Nhân viên Demo", "demo-employee@example.invalid"));
        certificates.HasData(new Certificate
        {
            Id = Guid.Parse("e1cc11bc-4306-4056-9531-7d359181c601"), Code = "CERT-DEMO",
            Name = "Chứng chỉ đào tạo nội bộ", PersonId = DemoEmployee, CreatedAt = date, UpdatedAt = date
        });
    }
}
