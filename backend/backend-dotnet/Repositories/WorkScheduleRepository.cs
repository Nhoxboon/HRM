using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class WorkScheduleRepository(HrmDbContext db)
{
    public Task<PageResponse<WorkScheduleDto>> SearchAsync(WorkScheduleSearchRequest request, PersonnelAccess access,
        Func<StaffWorkSchedule, WorkScheduleDto> map, CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request, access), request, map, token);

    public Task<List<StaffWorkSchedule>> SearchAllAsync(WorkScheduleSearchRequest request, PersonnelAccess access,
        CancellationToken token) =>
        SearchQuery(request, access).ToListAsync(token);

    public void Add(StaffWorkSchedule item) =>
        db.StaffWorkSchedules.Add(item);

    public ValueTask<StaffWorkSchedule?> FindForDeleteAsync(Guid id, CancellationToken token) =>
        db.StaffWorkSchedules.FindAsync([id], token);

    public Task<Staff?> FindStaffWithApprovedFaceAsync(Guid staffId, string login, CancellationToken token) =>
        db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item =>
            item.Id == staffId && !item.Voided && !item.Person.Voided &&
            db.Users.Any(user => !user.Voided && user.PersonId == item.Id && user.NormalizedUsername == login) &&
            db.FaceRegistrations.Any(face => face.PersonId == item.Id && face.AiEmbeddingId.HasValue &&
                !face.Voided && face.Active), token);

    public Task<bool> HasRecentReceiptAsync(Guid staffId, DateTimeOffset since, CancellationToken token) =>
        Receipts(staffId).AnyAsync(item => item.ReceivedAt >= since, token);

    public Task<bool> HasReceiptAsync(Guid staffId, string key, CancellationToken token) =>
        Receipts(staffId).AnyAsync(item => item.EventKey == key, token);

    public void AddAttendanceReceipt(AiAttendanceReceipt receipt) =>
        db.AiAttendanceReceipts.Add(receipt);

    public Task<StaffWorkSchedule?> FindForDateAsync(Guid staffId, DateOnly today, CancellationToken token) =>
        ReadSchedules().SingleOrDefaultAsync(
            item => item.StaffId == staffId && item.WorkingDate == today && !item.Voided, token);

    public Task<bool> HasStaffAsync(Guid staffId, CancellationToken token) =>
        db.Staff.AnyAsync(item => item.Id == staffId, token);

    public Task<decimal> CountWorkingDaysAsync(DateOnly fromDate, DateOnly toDate, Guid staffId, CancellationToken token) =>
        CompletedSchedules(db, fromDate, toDate).Where(item => item.StaffId == staffId)
            .SumAsync(item => item.ShiftWorkType == ShiftWorkType.FullDay ? 1m : 0.5m, token);

    internal static IQueryable<StaffWorkSchedule> CompletedSchedules(HrmDbContext db, DateOnly fromDate, DateOnly toDate) =>
        db.StaffWorkSchedules.Where(item => !item.Voided && item.ShiftWorkStatus == ShiftWorkStatus.WorkedFullHours &&
            item.WorkingDate >= fromDate && item.WorkingDate <= toDate);

    public Task<int> MarkAbsentAsync(DateOnly date, DateTimeOffset updatedAt, CancellationToken token) =>
        db.StaffWorkSchedules
            .Where(item => item.WorkingDate == date && !item.Voided && !item.IsLocked &&
                item.CheckIn == null && item.CheckOut == null &&
                (item.ShiftWorkStatus == ShiftWorkStatus.Created || item.ShiftWorkStatus == ShiftWorkStatus.NotYetDue))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ShiftWorkStatus, ShiftWorkStatus.Absent)
                .SetProperty(item => item.UpdatedBy, AuditedEntity.SystemActor)
                .SetProperty(item => item.UpdatedAt, updatedAt), token);

    private IQueryable<StaffWorkSchedule> SearchQuery(WorkScheduleSearchRequest request, PersonnelAccess access)
    {
        var query = ReadSchedules().AsNoTracking().Where(item => item.Voided == (request.Voided ?? false));
        if (!access.CanManage)
            query = query.Where(item => !item.Voided && !item.Staff.Voided && !item.Staff.Person.Voided && db.Users.Any(
                user => user.Id == access.UserId && !user.Voided && user.PersonId == item.StaffId));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Staff.StaffCode, keyword) ||
                EF.Functions.ILike(item.Staff.Person.DisplayName, keyword));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.StaffId is Guid staffId) query = query.Where(item => item.StaffId == staffId);
        if (request.CoordinatorId is Guid coordinatorId) query = query.Where(item => item.CoordinatorId == coordinatorId);
        if (request.ShiftWorkType is int type) query = query.Where(item => item.ShiftWorkType == (ShiftWorkType)type);
        if (request.ShiftWorkStatus is int status) query = query.Where(item => item.ShiftWorkStatus == (ShiftWorkStatus)status);
        if (request.IsLocked is bool locked) query = query.Where(item => item.IsLocked == locked);
        if (request.FromDate is { } start)
        {
            var from = VietnamTime.Date(start);
            query = query.Where(item => item.WorkingDate >= from);
        }
        if (request.ToDate is { } end)
        {
            var to = VietnamTime.Date(end);
            query = query.Where(item => item.WorkingDate <= to);
        }
        return (request.SortBy switch
        {
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            "workingDate" => SearchQueries.Sort(query, request, item => item.WorkingDate),
            "checkIn" => SearchQueries.Sort(query, request, item => item.CheckIn),
            "checkOut" => SearchQueries.Sort(query, request, item => item.CheckOut),
            "shiftWorkType" => SearchQueries.Sort(query, request, item => item.ShiftWorkType),
            "shiftWorkStatus" => SearchQueries.Sort(query, request, item => item.ShiftWorkStatus),
            "updatedAt" or "modifiedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        }).ThenBy(item => item.Id);
    }

    public Task<Guid?> FindOwnStaffIdAsync(Guid userId, CancellationToken token) =>
        db.Users.Where(user => user.Id == userId && !user.Voided && user.Person != null && !user.Person.Voided &&
                user.Person.Staff != null && !user.Person.Staff.Voided)
            .Select(user => user.PersonId).SingleOrDefaultAsync(token);

    private IQueryable<StaffWorkSchedule> ReadSchedules() =>
        db.StaffWorkSchedules.Include(item => item.Staff).ThenInclude(item => item.Person)
            .Include(item => item.Coordinator).ThenInclude(item => item!.Person);

    public Task<StaffWorkSchedule?> FindActiveAsync(Guid id, bool track, CancellationToken token)
    {
        var query = ReadSchedules();
        if (!track) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(item => item.Id == id && !item.Voided, token);
    }

    public async Task<TimekeepingPageDto> SearchTimekeepingAsync(TimekeepingSearchRequest request, PersonnelAccess access,
        DateOnly start, DateOnly end, Func<StaffWorkSchedule, string, TimekeepingRowDto> map, CancellationToken token)
    {
        var schedules = SearchQuery(new WorkScheduleSearchRequest { Keyword = request.Keyword }, access)
            .Where(item => item.WorkingDate >= start && item.WorkingDate <= end);
        // Npgsql dịch cách lấy giờ Việt Nam và cách phân loại thành biểu thức SQL.
        var classified = from item in schedules
                         let local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(item.CheckIn!.Value.UtcDateTime, VietnamTime.ZoneId)
                         let startMinute = item.ShiftWorkType == ShiftWorkType.Afternoon
                             ? ShiftRules.AfternoonStartMinutes : ShiftRules.MorningStartMinutes
                         let status = item.ShiftWorkStatus == ShiftWorkStatus.OnLeave ? ShiftRules.Leave :
                             item.ShiftWorkStatus == ShiftWorkStatus.Absent ? ShiftRules.Absent :
                             item.CheckIn == null ? ShiftRules.Pending :
                             local.Hour * 60 + local.Minute > startMinute ? ShiftRules.Late : ShiftRules.Present
                         select new { Schedule = item, Status = status };
        var counts = await classified.GroupBy(row => row.Status)
            .Select(group => new { Status = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(row => row.Status, row => row.Count, token);
        var filtered = request.Status is null ? classified : classified.Where(row => row.Status == request.Status);
        var page = await SearchQueries.PageAsync(filtered.OrderByDescending(row => row.Schedule.WorkingDate)
            .ThenBy(row => row.Schedule.Id), request, row => map(row.Schedule, row.Status), token);
        return new(page, new(counts.GetValueOrDefault(ShiftRules.Present), counts.GetValueOrDefault(ShiftRules.Late),
            counts.GetValueOrDefault(ShiftRules.Absent)));
    }

    private IQueryable<AiAttendanceReceipt> Receipts(Guid staffId) => db.AiAttendanceReceipts.Where(item => item.StaffId == staffId);
}
