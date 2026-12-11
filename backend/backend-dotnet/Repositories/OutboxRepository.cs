using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class OutboxRepository(HrmDbContext db)
{
    public async Task<FaceApprovalOutbox?> LockNextFaceApprovalAsync(CancellationToken token)
    {
        // Khóa dòng cũ nhất để các bản tin duyệt và bỏ duyệt được gửi đúng thứ tự.
        var pending = await db.FaceApprovalOutbox.FromSqlRaw("""
            SELECT * FROM hrm.face_approval_outbox
            WHERE "PublishedAt" IS NULL ORDER BY "Id" LIMIT 1 FOR UPDATE
            """).ToListAsync(token);
        return pending.SingleOrDefault();
    }

    public Task<Guid?> GetAiEmbeddingIdAsync(Guid registrationId, CancellationToken token) =>
        db.FaceRegistrations.Where(face => face.Id == registrationId)
            .Select(face => face.AiEmbeddingId).SingleAsync(token);

    public async Task<SalaryEmailOutbox?> LockNextSalaryEmailAsync(DateTimeOffset now, CancellationToken token)
    {
        // Mỗi worker khóa một thư để các instance khác tiếp tục với thư kế tiếp.
        var ready = await db.SalaryEmailOutbox.FromSqlInterpolated($"""
            SELECT * FROM hrm.salary_email_outbox
            WHERE "SentAt" IS NULL AND "FailedAt" IS NULL AND "NextAttemptAt" <= {now}
            ORDER BY "NextAttemptAt", "Id" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(token);
        return ready.SingleOrDefault();
    }
}
