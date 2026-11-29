using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/salary-result-item-details")]
[Authorize(Roles = HrmRoles.All)]
public sealed class SalaryResultItemDetailsController(PayrollResultService service) : ControllerBase
{
    [HttpPost("search")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PageResponse<SalaryResultDetailDto>> Search(PayrollSearchRequest request, CancellationToken token) =>
        service.SearchDetailsAsync(request, token);

    [HttpGet("all")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<SalaryResultDetailDto[]> All(CancellationToken token) => service.ListDetailsAsync(new(), token);

    [HttpGet("by-salary-result-item/{id:guid}")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<SalaryResultDetailDto[]> ByParent(Guid id, CancellationToken token) =>
        service.ListDetailsAsync(new() { SalaryResultItemId = id }, token);

    [HttpGet("{id:guid}")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<SalaryResultDetailDto> Get(Guid id, CancellationToken token) => service.GetDetailAsync(id, token);

    [HttpPost]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<SalaryResultDetailDto>> Create(SaveSalaryResultDetailRequest request, CancellationToken token)
    {
        var saved = await service.SaveDetailAsync(null, request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<SalaryResultDetailDto> Update(Guid id, SaveSalaryResultDetailRequest request, CancellationToken token) =>
        service.SaveDetailAsync(id, request, token);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeleteDetailAsync(id, token);
        return NoContent();
    }

    [HttpPost("export")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<SalaryResultDetailDto[]> Export(PayrollSearchRequest request, CancellationToken token) =>
        service.ListDetailsAsync(request, token);

    [HttpPost("current-user/search")]
    public Task<PageResponse<SalaryResultDetailDto>> SearchOwn(PayrollSearchRequest request, CancellationToken token) =>
        service.SearchOwnDetailsAsync(PersonnelAccess.From(User).UserId, request, token);
}
