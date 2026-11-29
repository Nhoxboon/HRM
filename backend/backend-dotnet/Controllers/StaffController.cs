using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/staff")]
[Authorize(Roles = HrmRoles.All)]
public sealed class StaffController(StaffService staff) : ControllerBase
{
    [HttpGet, Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PageResponse<StaffDto>> Get([FromQuery] StaffSearchRequest request, CancellationToken token) =>
        staff.SearchAsync(request, token);

    [HttpPost("search"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PageResponse<StaffDto>> Search(StaffSearchRequest request, CancellationToken token) =>
        staff.SearchAsync(request, token);

    [HttpPost("export"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<IReadOnlyList<StaffDto>> Export(StaffSearchRequest request, CancellationToken token) =>
        staff.ExportAsync(request, token);

    [HttpGet("all"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<IReadOnlyList<StaffDto>> All(CancellationToken token) => staff.GetAllAsync(token);

    [HttpGet("current")]
    public async Task<IActionResult> Current(CancellationToken token) =>
        new JsonResult(await staff.GetCurrentAsync(PersonnelAccess.From(User).UserId, token));

    [HttpGet("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<StaffDto> GetById(Guid id, CancellationToken token) => staff.GetAsync(id, token);

    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<StaffDto>> Create(SaveStaffRequest request, CancellationToken token)
    {
        var item = await staff.SaveAsync(null, request, token);
        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<StaffDto> Update(Guid id, SaveStaffRequest request, CancellationToken token) =>
        staff.SaveAsync(id, request, token);

    [HttpDelete("{id:guid}"), Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await staff.DeleteAsync(id, token);
        return NoContent();
    }
}
