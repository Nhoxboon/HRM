using System.Data;
using System.Security.Cryptography;
using System.Text;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class WorkScheduleService(HrmDbContext db, TimeProvider clock)
{
    private const string Present = "present";
    private const string Late = "late";
    private const string Absent = "absent";
    private const string Leave = "leave";
    private const string Pending = "pending";

    public Task<PageResponse<WorkScheduleDto>> SearchAsync(WorkScheduleSearchRequest request, PersonnelAccess access,
        CancellationToken token) => SearchQueries.PageAsync(SearchQuery(request, access), request, ToDto, token);

    public async Task<IReadOnlyList<WorkScheduleDto>> ExportAsync(WorkScheduleSearchRequest request, PersonnelAccess access,
        CancellationToken token) => (await SearchQuery(request, access).ToListAsync(token)).Select(ToDto).ToArray();

    public async Task<WorkScheduleDto> GetAsync(Guid id, CancellationToken token) =>
        ToDto(await FindAsync(ReadSchedules().AsNoTracking(), id, token));

    public async Task<TimekeepingPageDto> SearchTimekeepingAsync(TimekeepingSearchRequest request, PersonnelAccess access,
        CancellationToken token)
    {
        var today = VietnamTime.Date(clock.GetUtcNow());
        var monday = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
        var (start, end) = request.Period switch
        {
            "today" => (today, today),
            "week" => (monday, monday.AddDays(6)),
            "month" => (new DateOnly(today.Year, today.Month, 1),
                new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))),
            _ => throw new PersonnelValidationException("Bộ lọc thời gian phải là Hôm nay, Tuần này hoặc Tháng này.")
        };
        if (request.Status is not (null or Present or Late or Absent or Leave or Pending))
            throw new PersonnelValidationException("Trạng thái chấm công không hợp lệ.");

        var schedules = SearchQuery(new WorkScheduleSearchRequest { Keyword = request.Keyword }, access)
            .Where(item => item.WorkingDate >= start && item.WorkingDate <= end);
        // Npgsql dịch cách lấy giờ Việt Nam và cách phân loại thành biểu thức SQL.
        var classified = from item in schedules
                         let local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(item.CheckIn!.Value.UtcDateTime, VietnamTime.ZoneId)
                         let startMinute = item.ShiftWorkType == ShiftWorkType.Afternoon
                             ? ShiftRules.AfternoonStartMinutes : ShiftRules.MorningStartMinutes
                         let status = item.ShiftWorkStatus == ShiftWorkStatus.OnLeave ? Leave :
                             item.ShiftWorkStatus == ShiftWorkStatus.Absent ? Absent :
                             item.CheckIn == null ? Pending :
                             local.Hour * 60 + local.Minute > startMinute ? Late : Present
                         select new { Schedule = item, Status = status };

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var counts = await classified.GroupBy(row => row.Status)
            .Select(group => new { Status = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(row => row.Status, row => row.Count, token);
        var filtered = request.Status is null ? classified : classified.Where(row => row.Status == request.Status);
        var page = await SearchQueries.PageAsync(filtered.OrderByDescending(row => row.Schedule.WorkingDate)
            .ThenBy(row => row.Schedule.Id), request, row => ToTimekeepingRow(row.Schedule, row.Status), token);
        await transaction.CommitAsync(token);
        return new(page, new(counts.GetValueOrDefault(Present), counts.GetValueOrDefault(Late), counts.GetValueOrDefault(Absent)));
    }

    public async Task<TimekeepingRowDto> UpdateTimekeepingAsync(Guid id, TimekeepingUpdateRequest request,
        CancellationToken token)
    {
        var item = await FindAsync(ReadSchedules(), id, token);
        EnsureUnlocked(item);
        if (item.UpdatedAt != request.ModifiedAt)
            throw new WorkScheduleConflictException("Ca đã thay đổi. Hãy tải lại bảng chấm công trước khi cập nhật.");
        if (request.Status is not (Present or Late or Absent or Leave or Pending))
            throw new PersonnelValidationException("Trạng thái chấm công không hợp lệ.");
        if (request.Status is (Absent or Leave or Pending) && (request.CheckIn.HasValue || request.CheckOut.HasValue))
            throw new PersonnelValidationException("Hãy xóa giờ vào và giờ ra khi chọn trạng thái này.");
        if (request.Status is (Present or Late) && !request.CheckIn.HasValue)
            throw new PersonnelValidationException("Cần nhập giờ vào cho ca có mặt hoặc đi muộn.");

        var originalStatus = item.ShiftWorkStatus;
        var sameTimes = item.CheckIn == request.CheckIn && item.CheckOut == request.CheckOut;
        item.CheckIn = request.CheckIn;
        item.CheckOut = request.CheckOut;
        ValidateCheckTimes(item);
        var requestedStatus = request.Status switch
        {
            Absent => ShiftWorkStatus.Absent,
            Leave => ShiftWorkStatus.OnLeave,
            Pending when originalStatus == ShiftWorkStatus.NotYetDue => ShiftWorkStatus.NotYetDue,
            _ when sameTimes && originalStatus is (ShiftWorkStatus.InsufficientHours or ShiftWorkStatus.WorkedFullHours)
                => (ShiftWorkStatus?)originalStatus,
            _ => null
        };
        item.ShiftWorkStatus = ResolveStatus(item, requestedStatus);
        if (request.Status != TimekeepingStatus(item))
            throw new PersonnelValidationException("Trạng thái không khớp giờ vào của ca. Hãy kiểm tra lại giờ hoặc trạng thái.");
        item.AttendanceNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        item.UpdatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        await db.SaveChangesAsync(token);
        return ToTimekeepingRow(item, request.Status);
    }

    public async Task<WorkScheduleDto> SaveAsync(Guid? id, SaveWorkScheduleRequest request, PersonnelAccess access,
        CancellationToken token)
    {
        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        var item = id is Guid scheduleId ? await FindAsync(ReadSchedules(), scheduleId, token)
            : new StaffWorkSchedule { CreatedAt = now };
        EnsureUnlocked(item);

        var staffId = request.Staff?.Id ?? request.StaffId ?? (id.HasValue ? item.StaffId : null);
        if (!staffId.HasValue || staffId == Guid.Empty)
            throw new PersonnelValidationException("Cần chọn nhân viên được phân ca.");
        item.Staff = await FindStaffAsync(staffId.Value, item.StaffId, token);
        item.StaffId = item.Staff.Id;

        var coordinatorId = request.Coordinator?.Id ?? request.CoordinatorId;
        if (!id.HasValue && !coordinatorId.HasValue) coordinatorId = await OwnStaffIdAsync(access.UserId, token);
        if (coordinatorId is Guid coordinator)
        {
            item.Coordinator = await FindStaffAsync(coordinator, item.CoordinatorId, token);
            item.CoordinatorId = coordinator;
        }

        if (!request.WorkingDate.HasValue && !id.HasValue && (request.CheckIn.HasValue || request.CheckOut.HasValue))
            throw new PersonnelValidationException("Cần chọn ngày làm việc khi nhập giờ chấm công.");
        item.WorkingDate = request.WorkingDate ?? (id.HasValue ? item.WorkingDate : VietnamTime.Date(now));
        item.ShiftWorkType = (ShiftWorkType?)request.ShiftWorkType ?? item.ShiftWorkType;
        item.CheckIn = request.CheckIn;
        item.CheckOut = request.CheckOut;
        ValidateCheckTimes(item);
        var requestedStatus = (ShiftWorkStatus?)request.ShiftWorkStatus ??
            (item.ShiftWorkStatus == ShiftWorkStatus.OnLeave ? (ShiftWorkStatus?)ShiftWorkStatus.OnLeave : null);
        item.ShiftWorkStatus = ResolveStatus(item, requestedStatus);
        item.IsLocked = request.IsLocked ?? item.IsLocked;
        item.UpdatedAt = now;
        if (!id.HasValue) db.StaffWorkSchedules.Add(item);
        await db.SaveChangesAsync(token);
        return ToDto(item);
    }

    public async Task<WorkScheduleDto> SetLockedAsync(Guid id, bool isLocked, CancellationToken token)
    {
        var item = await FindAsync(ReadSchedules(), id, token);
        if (item.IsLocked != isLocked)
        {
            item.IsLocked = isLocked;
            item.UpdatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
            await db.SaveChangesAsync(token);
        }
        return ToDto(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var item = await db.StaffWorkSchedules.FindAsync([id], token) ?? throw MissingSchedule();
        if (item.Voided) return;
        EnsureUnlocked(item);
        item.Voided = true;
        item.UpdatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        await db.SaveChangesAsync(token);
    }

    public async Task<WorkScheduleDto> RecordAttendanceAsync(AttendanceRequest request, PersonnelAccess access,
        CancellationToken token)
    {
        if (request.ShiftWorkType is < 1 or > 3)
            throw new PersonnelValidationException("Loại ca phải là 1, 2 hoặc 3.");
        var action = request.Action?.Trim().ToLowerInvariant();
        if (action is not (null or "check-in" or "check-out"))
            throw new PersonnelValidationException("Action phải là check-in hoặc check-out.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var staffId = await ResolveStaffIdAsync(request.StaffId, access, token);
        var staff = await FindStaffAsync(staffId, existingId: null, token);
        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        var item = await ApplyAttendanceAsync(staff, request.ShiftWorkType, action, now, token);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return ToDto(item);
    }

    internal async Task RecordAiAttendanceAsync(AiAttendanceEvent message, string? messageId, CancellationToken token)
    {
        if (message.StaffId == Guid.Empty || string.IsNullOrWhiteSpace(message.Username) ||
            message.Username.Length > 100 || message.ShiftWorkType is < 1 or > 3)
            throw new InvalidAiEventException("Bản tin chấm công thiếu thông tin hoặc loại ca sai.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var login = AccountQueries.Normalize(message.Username);
        var staff = await db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item =>
            item.Id == message.StaffId && !item.Voided && !item.Person.Voided &&
            db.Users.Any(user => !user.Voided && user.PersonId == item.Id && user.NormalizedUsername == login) &&
            db.FaceRegistrations.Any(face => face.PersonId == item.Id && face.AiEmbeddingId.HasValue &&
                !face.Voided && face.Active), token)
            ?? throw new InvalidAiEventException("Tài khoản và nhân viên không khớp hoặc chưa có khuôn mặt đã duyệt.");

        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        var key = string.IsNullOrWhiteSpace(messageId) ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(messageId)));
        var receipts = db.AiAttendanceReceipts.Where(item => item.StaffId == staff.Id);
        // Publisher cũ không có mã sự kiện. Cửa sổ này tồn tại trong DB nên vẫn có tác dụng sau khi restart.
        var duplicate = key is null
            ? await receipts.AnyAsync(item => item.ReceivedAt >= now.AddSeconds(-60), token)
            : await receipts.AnyAsync(item => item.EventKey == key, token);
        if (duplicate) return;

        try
        {
            await ApplyAttendanceAsync(staff, message.ShiftWorkType, action: null, now, token);
        }
        catch (WorkScheduleConflictException)
        {
            // Ca khóa, đã đủ hai mốc hoặc thời điểm sai vẫn là kết quả cuối cho bản tin này.
        }
        db.AiAttendanceReceipts.Add(new AiAttendanceReceipt { StaffId = staff.Id, EventKey = key, ReceivedAt = now });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    private async Task<StaffWorkSchedule> ApplyAttendanceAsync(Staff staff, int? shiftWorkType, string? action,
        DateTimeOffset now, CancellationToken token)
    {
        var staffId = staff.Id;
        var today = VietnamTime.Date(now);
        var item = await ReadSchedules().SingleOrDefaultAsync(
            item => item.StaffId == staffId && item.WorkingDate == today && !item.Voided, token);
        var isNew = item is null;
        item ??= new StaffWorkSchedule
        {
            StaffId = staffId, Staff = staff, WorkingDate = today, CreatedAt = now,
            ShiftWorkType = (ShiftWorkType?)shiftWorkType ?? ShiftWorkType.FullDay
        };
        EnsureUnlocked(item);

        // Action tường minh cho phép gọi lại sau timeout mà vẫn giữ mốc giờ đã lưu.
        if (item.ShiftWorkStatus is ShiftWorkStatus.OnLeave)
            throw new WorkScheduleConflictException("Ca này đã được đánh dấu nghỉ phép.");
        if ((action == "check-in" && item.CheckIn.HasValue) || (action == "check-out" && item.CheckOut.HasValue))
        {
            return item;
        }

        if (!item.CheckIn.HasValue)
        {
            if (action == "check-out")
                throw new WorkScheduleConflictException("Cần check-in trước khi check-out.");
            item.CheckIn = now;
            item.ShiftWorkStatus = ShiftWorkStatus.CheckedIn;
        }
        else
        {
            if (item.CheckOut.HasValue)
                throw new WorkScheduleConflictException("Nhân viên đã check-in và check-out trong ngày.");
            if (now < item.CheckIn.Value)
                throw new WorkScheduleConflictException("Giờ hiện tại sớm hơn giờ check-in đã ghi.");
            item.CheckOut = now;
            var completedShift = ShiftRules.CompletedShift(item.CheckIn.Value, now);
            item.ShiftWorkType = completedShift ?? item.ShiftWorkType;
            item.ShiftWorkStatus = completedShift.HasValue
                ? ShiftWorkStatus.WorkedFullHours : ShiftWorkStatus.InsufficientHours;
        }
        item.UpdatedAt = now;
        if (isNew) db.StaffWorkSchedules.Add(item);
        return item;
    }

    public async Task<WorkingDaysDto> GetWorkingDaysAsync(Guid? requestedStaffId, DateOnly fromDate, DateOnly toDate,
        PersonnelAccess access, CancellationToken token)
    {
        if (fromDate > toDate) throw new PersonnelValidationException("Ngày cuối phải từ ngày bắt đầu trở đi.");
        var staffId = await ResolveStaffIdAsync(requestedStaffId, access, token);
        if (!await db.Staff.AnyAsync(item => item.Id == staffId, token))
            throw new CatalogNotFoundException("Không tìm thấy nhân viên.");
        var days = await CompletedSchedules(db, fromDate, toDate).Where(item => item.StaffId == staffId)
            .SumAsync(item => item.ShiftWorkType == ShiftWorkType.FullDay ? 1m : 0.5m, token);
        return new WorkingDaysDto(staffId, fromDate, toDate, days);
    }

    internal static IQueryable<StaffWorkSchedule> CompletedSchedules(HrmDbContext db, DateOnly fromDate, DateOnly toDate) =>
        db.StaffWorkSchedules.Where(item => !item.Voided && item.ShiftWorkStatus == ShiftWorkStatus.WorkedFullHours &&
            item.WorkingDate >= fromDate && item.WorkingDate <= toDate);

    internal Task<int> MarkAbsentAsync(DateOnly date, CancellationToken token)
    {
        var updatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        // Điều kiện và UPDATE nằm trong một câu SQL; nếu ca vừa chấm công hoặc khóa thì PostgreSQL bỏ qua.
        return db.StaffWorkSchedules
            .Where(item => item.WorkingDate == date && !item.Voided && !item.IsLocked &&
                item.CheckIn == null && item.CheckOut == null &&
                (item.ShiftWorkStatus == ShiftWorkStatus.Created || item.ShiftWorkStatus == ShiftWorkStatus.NotYetDue))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ShiftWorkStatus, ShiftWorkStatus.Absent)
                .SetProperty(item => item.UpdatedBy, AuditedEntity.SystemActor)
                .SetProperty(item => item.UpdatedAt, updatedAt), token);
    }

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

    private async Task<Guid> ResolveStaffIdAsync(Guid? requestedId, PersonnelAccess access, CancellationToken token)
    {
        if (access.CanManage && requestedId is Guid selected) return selected;
        var own = await OwnStaffIdAsync(access.UserId, token);
        if (requestedId.HasValue && own != requestedId)
            throw new WorkScheduleForbiddenException();
        return own ?? throw new CatalogNotFoundException("Tài khoản chưa có hồ sơ nhân viên đang hoạt động.");
    }

    private Task<Guid?> OwnStaffIdAsync(Guid userId, CancellationToken token) =>
        db.Users.Where(user => user.Id == userId && !user.Voided && user.Person != null && !user.Person.Voided &&
                user.Person.Staff != null && !user.Person.Staff.Voided)
            .Select(user => user.PersonId).SingleOrDefaultAsync(token);

    private async Task<Staff> FindStaffAsync(Guid id, Guid? existingId, CancellationToken token) =>
        await db.Staff.Include(item => item.Person).SingleOrDefaultAsync(item =>
                item.Id == id && (item.Id == existingId || (!item.Voided && !item.Person.Voided)), token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên.");

    private IQueryable<StaffWorkSchedule> ReadSchedules() =>
        db.StaffWorkSchedules.Include(item => item.Staff).ThenInclude(item => item.Person)
            .Include(item => item.Coordinator).ThenInclude(item => item!.Person);

    private static async Task<StaffWorkSchedule> FindAsync(IQueryable<StaffWorkSchedule> query, Guid id,
        CancellationToken token) => await query.SingleOrDefaultAsync(item => item.Id == id && !item.Voided, token)
            ?? throw MissingSchedule();

    private static void ValidateCheckTimes(StaffWorkSchedule item)
    {
        if (item.CheckOut.HasValue && (!item.CheckIn.HasValue || item.CheckOut < item.CheckIn))
            throw new PersonnelValidationException("Giờ check-out phải từ giờ check-in trở đi.");
        if ((item.CheckIn is { } start && VietnamTime.Date(start) != item.WorkingDate) ||
            (item.CheckOut is { } end && VietnamTime.Date(end) != item.WorkingDate))
            throw new PersonnelValidationException("Giờ chấm công phải thuộc ngày làm việc theo giờ Việt Nam.");
    }

    private static ShiftWorkStatus ResolveStatus(StaffWorkSchedule item, ShiftWorkStatus? requested)
    {
        if (!item.CheckIn.HasValue)
        {
            if (requested is ShiftWorkStatus.CheckedIn or ShiftWorkStatus.InsufficientHours or ShiftWorkStatus.WorkedFullHours)
                throw new PersonnelValidationException("Trạng thái này cần có giờ chấm công.");
            return requested ?? ShiftWorkStatus.Created;
        }
        if (requested is ShiftWorkStatus.Absent or ShiftWorkStatus.OnLeave)
            throw new PersonnelValidationException("Ca đã chấm công không thể đánh dấu nghỉ.");
        if (item.CheckOut is not { } end)
        {
            if (requested is ShiftWorkStatus.InsufficientHours or ShiftWorkStatus.WorkedFullHours)
                throw new PersonnelValidationException("Trạng thái này cần có giờ check-out.");
            return ShiftWorkStatus.CheckedIn;
        }
        if (requested is ShiftWorkStatus.InsufficientHours or ShiftWorkStatus.WorkedFullHours) return requested.Value;
        return ShiftRules.Covers(item.ShiftWorkType, item.CheckIn.Value, end)
            ? ShiftWorkStatus.WorkedFullHours : ShiftWorkStatus.InsufficientHours;
    }

    private static WorkScheduleDto ToDto(StaffWorkSchedule item) => new(item.Id, item.StaffId,
        PersonnelMapper.StaffSummary(item.Staff), item.WorkingDate, item.ShiftWorkType, item.ShiftWorkStatus,
        ToVietnamTime(item.CheckIn), ToVietnamTime(item.CheckOut), item.CoordinatorId,
        item.Coordinator is { } coordinator ? PersonnelMapper.StaffSummary(coordinator) : null,
        item.IsLocked, item.Voided, item.ShiftWorkStatus == ShiftWorkStatus.WorkedFullHours && !item.Voided
            ? item.ShiftWorkType == ShiftWorkType.FullDay ? 1m : 0.5m : 0m, item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };

    private static string TimekeepingStatus(StaffWorkSchedule item)
    {
        if (item.ShiftWorkStatus == ShiftWorkStatus.OnLeave) return Leave;
        if (item.ShiftWorkStatus == ShiftWorkStatus.Absent) return Absent;
        if (item.CheckIn is not { } checkIn) return Pending;
        var local = VietnamTime.Local(checkIn);
        return local.Hour * 60 + local.Minute > ShiftRules.StartMinutes(item.ShiftWorkType) ? Late : Present;
    }

    private static TimekeepingRowDto ToTimekeepingRow(StaffWorkSchedule item, string status) =>
        new(item.Id, PersonnelMapper.StaffSummary(item.Staff), item.WorkingDate, ToVietnamTime(item.CheckIn),
            ToVietnamTime(item.CheckOut), status, item.AttendanceNote, item.IsLocked, item.UpdatedAt)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };

    private static DateTimeOffset? ToVietnamTime(DateTimeOffset? value) => value.HasValue ? VietnamTime.Local(value.Value) : null;

    private static void EnsureUnlocked(StaffWorkSchedule item)
    {
        if (item.IsLocked) throw new WorkScheduleConflictException("Ca làm việc đã khóa.");
    }

    private static CatalogNotFoundException MissingSchedule() => new("Không tìm thấy ca làm việc.");
}

public sealed class WorkScheduleConflictException(string message) : Exception(message);
public sealed class WorkScheduleForbiddenException() : Exception("Bạn chỉ có quyền chấm công và xem ngày công của mình.");
