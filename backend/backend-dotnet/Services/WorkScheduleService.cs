using System.Data;
using System.Security.Cryptography;
using System.Text;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using backend_dotnet.Security;

using static backend_dotnet.Services.ShiftRules;

namespace backend_dotnet.Services;

public sealed class WorkScheduleService(WorkScheduleRepository repository, StaffRepository staffRepository,
    HrmUnitOfWork unitOfWork, TimeProvider clock)
{
    public Task<PageResponse<WorkScheduleDto>> SearchAsync(WorkScheduleSearchRequest request, PersonnelAccess access,
        CancellationToken token) => repository.SearchAsync(request, access, ToDto, token);

    public async Task<IReadOnlyList<WorkScheduleDto>> ExportAsync(WorkScheduleSearchRequest request, PersonnelAccess access,
        CancellationToken token) => (await repository.SearchAllAsync(request, access, token)).Select(ToDto).ToArray();

    public async Task<WorkScheduleDto> GetAsync(Guid id, CancellationToken token) =>
        ToDto(await FindScheduleAsync(id, false, token));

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

        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var page = await repository.SearchTimekeepingAsync(request, access, start, end, ToTimekeepingRow, token);
        await transaction.CommitAsync(token);
        return page;
    }

    public async Task<TimekeepingRowDto> UpdateTimekeepingAsync(Guid id, TimekeepingUpdateRequest request,
        CancellationToken token)
    {
        var item = await FindScheduleAsync(id, true, token);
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
        await unitOfWork.SaveChangesAsync(token);
        return ToTimekeepingRow(item, request.Status);
    }

    public async Task<WorkScheduleDto> SaveAsync(Guid? id, SaveWorkScheduleRequest request, PersonnelAccess access,
        CancellationToken token)
    {
        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        var item = id is Guid scheduleId ? await FindScheduleAsync(scheduleId, true, token)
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
        if (!id.HasValue) repository.Add(item);
        await unitOfWork.SaveChangesAsync(token);
        return ToDto(item);
    }

    public async Task<WorkScheduleDto> SetLockedAsync(Guid id, bool isLocked, CancellationToken token)
    {
        var item = await FindScheduleAsync(id, true, token);
        if (item.IsLocked != isLocked)
        {
            item.IsLocked = isLocked;
            item.UpdatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(token);
        }
        return ToDto(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var item = await repository.FindForDeleteAsync(id, token) ?? throw MissingSchedule();
        if (item.Voided) return;
        EnsureUnlocked(item);
        item.Voided = true;
        item.UpdatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(token);
    }

    public async Task<WorkScheduleDto> RecordAttendanceAsync(AttendanceRequest request, PersonnelAccess access,
        CancellationToken token)
    {
        if (request.ShiftWorkType is < 1 or > 3)
            throw new PersonnelValidationException("Loại ca phải là 1, 2 hoặc 3.");
        var action = request.Action?.Trim().ToLowerInvariant();
        if (action is not (null or "check-in" or "check-out"))
            throw new PersonnelValidationException("Action phải là check-in hoặc check-out.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var staffId = await ResolveStaffIdAsync(request.StaffId, access, token);
        var staff = await FindStaffAsync(staffId, existingId: null, token);
        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        var item = await ApplyAttendanceAsync(staff, request.ShiftWorkType, action, now, token);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return ToDto(item);
    }

    internal async Task RecordAiAttendanceAsync(AiAttendanceEvent message, string? messageId, CancellationToken token)
    {
        if (message.StaffId == Guid.Empty || string.IsNullOrWhiteSpace(message.Username) ||
            message.Username.Length > 100 || message.ShiftWorkType is < 1 or > 3)
            throw new InvalidAiEventException("Bản tin chấm công thiếu thông tin hoặc loại ca sai.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var login = AccountQueries.Normalize(message.Username);
        var staff = await repository.FindStaffWithApprovedFaceAsync(message.StaffId, login, token)
            ?? throw new InvalidAiEventException("Tài khoản và nhân viên không khớp hoặc chưa có khuôn mặt đã duyệt.");

        var now = VietnamTime.ToStorageTime(clock.GetUtcNow());
        var key = string.IsNullOrWhiteSpace(messageId) ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(messageId)));
        // Publisher cũ không có mã sự kiện. Cửa sổ này tồn tại trong DB nên vẫn có tác dụng sau khi restart.
        var duplicate = key is null
            ? await repository.HasRecentReceiptAsync(staff.Id, now.AddSeconds(-60), token)
            : await repository.HasReceiptAsync(staff.Id, key, token);
        if (duplicate) return;

        try
        {
            await ApplyAttendanceAsync(staff, message.ShiftWorkType, action: null, now, token);
        }
        catch (WorkScheduleConflictException)
        {
            // Ca khóa, đã đủ hai mốc hoặc thời điểm sai vẫn là kết quả cuối cho bản tin này.
        }
        repository.AddAttendanceReceipt(new AiAttendanceReceipt { StaffId = staff.Id, EventKey = key, ReceivedAt = now });
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    private async Task<StaffWorkSchedule> ApplyAttendanceAsync(Staff staff, int? shiftWorkType, string? action,
        DateTimeOffset now, CancellationToken token)
    {
        var staffId = staff.Id;
        var today = VietnamTime.Date(now);
        var item = await repository.FindForDateAsync(staffId, today, token);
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
        if (isNew) repository.Add(item);
        return item;
    }

    public async Task<WorkingDaysDto> GetWorkingDaysAsync(Guid? requestedStaffId, DateOnly fromDate, DateOnly toDate,
        PersonnelAccess access, CancellationToken token)
    {
        if (fromDate > toDate) throw new PersonnelValidationException("Ngày cuối phải từ ngày bắt đầu trở đi.");
        var staffId = await ResolveStaffIdAsync(requestedStaffId, access, token);
        if (!await repository.HasStaffAsync(staffId, token))
            throw new CatalogNotFoundException("Không tìm thấy nhân viên.");
        var days = await repository.CountWorkingDaysAsync(fromDate, toDate, staffId, token);
        return new WorkingDaysDto(staffId, fromDate, toDate, days);
    }

    internal Task<int> MarkAbsentAsync(DateOnly date, CancellationToken token)
    {
        var updatedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        // Điều kiện và UPDATE nằm trong một câu SQL; nếu ca vừa chấm công hoặc khóa thì PostgreSQL bỏ qua.
        return repository.MarkAbsentAsync(date, updatedAt, token);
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
        repository.FindOwnStaffIdAsync(userId, token);

    private async Task<Staff> FindStaffAsync(Guid id, Guid? existingId, CancellationToken token) =>
        await staffRepository.FindAssignableAsync(id, existingId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên.");

    private async Task<StaffWorkSchedule> FindScheduleAsync(Guid id, bool track, CancellationToken token) =>
        await repository.FindActiveAsync(id, track, token) ?? throw MissingSchedule();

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
