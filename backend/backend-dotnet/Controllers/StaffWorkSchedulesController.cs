using System.Text.Json;
using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Options;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.All)]
[Route("api/staff-work-schedules")]
public sealed class StaffWorkSchedulesController(WorkScheduleService schedules, IOptions<JsonOptions> json) : ControllerBase
{
    private PersonnelAccess Access => PersonnelAccess.From(User);

    [HttpPost("search")]
    public Task<PageResponse<WorkScheduleDto>> Search(WorkScheduleSearchRequest request, CancellationToken token) =>
        schedules.SearchAsync(request, Access, token);

    [HttpPost("timekeeping/search"), Authorize(Roles = HrmRoles.Admin + "," + HrmRoles.Hr)]
    public Task<TimekeepingPageDto> SearchTimekeeping(TimekeepingSearchRequest request, CancellationToken token) =>
        schedules.SearchTimekeepingAsync(request, Access, token);

    [HttpPatch("{id:guid}/timekeeping"), Authorize(Roles = HrmRoles.Admin + "," + HrmRoles.Hr)]
    public Task<TimekeepingRowDto> UpdateTimekeeping(Guid id, TimekeepingUpdateRequest request, CancellationToken token) =>
        schedules.UpdateTimekeepingAsync(id, request, token);

    [HttpGet("all"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<IReadOnlyList<WorkScheduleDto>> All(CancellationToken token) => schedules.ExportAsync(new(), Access, token);

    [HttpPost("export"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<IReadOnlyList<WorkScheduleDto>> Export(WorkScheduleSearchRequest request, CancellationToken token) =>
        schedules.ExportAsync(request, Access, token);

    [HttpGet("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<WorkScheduleDto> GetById(Guid id, CancellationToken token) => schedules.GetAsync(id, token);

    [HttpGet("working-days")]
    public Task<WorkingDaysDto> WorkingDays([FromQuery] Guid? staffId, [FromQuery, BindRequired] DateOnly fromDate,
        [FromQuery, BindRequired] DateOnly toDate, CancellationToken token) =>
        schedules.GetWorkingDaysAsync(staffId, fromDate, toDate, Access, token);

    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<WorkScheduleDto>> Create(SaveWorkScheduleRequest request, CancellationToken token)
    {
        var schedule = await schedules.SaveAsync(null, request, Access, token);
        return CreatedAtAction(nameof(GetById), new { id = schedule.Id }, schedule);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<WorkScheduleDto> Update(Guid id, SaveWorkScheduleRequest request, CancellationToken token) =>
        schedules.SaveAsync(id, request, Access, token);

    [HttpPatch("{id:guid}/lock"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<WorkScheduleDto> SetLocked(Guid id, WorkScheduleLockRequest request, CancellationToken token) =>
        schedules.SetLockedAsync(id, request.IsLocked!.Value, token);

    [HttpDelete("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await schedules.DeleteAsync(id, token);
        return NoContent();
    }

    [HttpPost("attendance"), Consumes("application/json"), RequestSizeLimit(64 * 1024)]
    public Task<WorkScheduleDto> Attendance(AttendanceRequest request, CancellationToken token) =>
        schedules.RecordAttendanceAsync(request, Access, token);

    // Giữ định dạng JSON part tên data của client cũ. Ảnh nhận diện thuộc luồng AI.
    [HttpPost("attendance"), Consumes("multipart/form-data"), RequestSizeLimit(64 * 1024)]
    public async Task<WorkScheduleDto> AttendanceForm(CancellationToken token)
    {
        var form = await Request.ReadFormAsync(token);
        if (form.Files.GetFiles("images").Count > 0)
            throw new PersonnelValidationException("Chấm công thủ công chỉ nhận thông tin ca. Ảnh đi qua luồng chấm công AI.");
        AttendanceRequest? request;
        try
        {
            if (form.Files.GetFile("data") is { } part)
            {
                await using var stream = part.OpenReadStream();
                request = await JsonSerializer.DeserializeAsync<AttendanceRequest>(stream, json.Value.JsonSerializerOptions, token);
            }
            else
            {
                var value = form["data"].ToString();
                request = string.IsNullOrWhiteSpace(value) ? null
                    : JsonSerializer.Deserialize<AttendanceRequest>(value, json.Value.JsonSerializerOptions);
            }
        }
        catch (JsonException)
        {
            throw new PersonnelValidationException("Phần data phải là JSON chấm công hợp lệ.");
        }
        if (request is null) throw new PersonnelValidationException("Cần gửi phần data để chấm công.");
        return await schedules.RecordAttendanceAsync(request, Access, token);
    }
}
