using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Data;

internal static class AiAttendanceModel
{
    public static void Configure(ModelBuilder model)
    {
        var registrations = model.Entity<FaceRegistration>();
        registrations.ToTable("face_registrations");
        registrations.Property(item => item.ObjectKey).HasMaxLength(255);
        registrations.Property(item => item.Angle).HasMaxLength(10);
        registrations.Property(item => item.ModelVersion).HasMaxLength(100);
        registrations.Property(item => item.UpdatedAt).IsConcurrencyToken();
        registrations.HasIndex(item => item.AiEmbeddingId).IsUnique();
        registrations.HasOne(item => item.Person).WithMany().HasForeignKey(item => item.PersonId).OnDelete(DeleteBehavior.Restrict);
        registrations.HasOne(item => item.ManualImage).WithMany().HasForeignKey(item => item.ManualImageId)
            .OnDelete(DeleteBehavior.Restrict);

        var receipts = model.Entity<AiAttendanceReceipt>();
        receipts.ToTable("ai_attendance_receipts");
        receipts.Property(item => item.EventKey).HasMaxLength(64);
        receipts.HasIndex(item => new { item.StaffId, item.EventKey }).IsUnique();
        receipts.HasIndex(item => new { item.StaffId, item.ReceivedAt });
        receipts.HasOne<Staff>().WithMany().HasForeignKey(item => item.StaffId).OnDelete(DeleteBehavior.Restrict);

        var outbox = model.Entity<FaceApprovalOutbox>();
        outbox.ToTable("face_approval_outbox");
        outbox.Property(item => item.ApprovedBy).HasMaxLength(100);
        outbox.HasOne(item => item.FaceRegistration).WithMany().HasForeignKey(item => item.FaceRegistrationId)
            .OnDelete(DeleteBehavior.Restrict);
        outbox.HasIndex(item => item.Id).HasDatabaseName("ix_face_approval_outbox_pending").HasFilter(""" "PublishedAt" IS NULL """);
    }
}
