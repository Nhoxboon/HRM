using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/salary-template-items")]
[Authorize(Roles = HrmRoles.All)]
public sealed class SalaryTemplateItemsController(PayrollCatalogService service) : ControllerBase
{
    [HttpPost("search")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PageResponse<SalaryTemplateItemDto>> Search(PayrollSearchRequest request, CancellationToken token) =>
        service.SearchTemplateItemsAsync(request, token);

    [HttpGet]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PageResponse<SalaryTemplateItemDto>> List([FromQuery] PayrollSearchRequest request, CancellationToken token) =>
        service.SearchTemplateItemsAsync(request, token);

    [HttpGet("all")]
    public async Task<IActionResult> All(CancellationToken token)
    {
        var access = PersonnelAccess.From(User);
        if (!access.CanManage) return Ok(await service.OwnTemplateItemOptionsAsync(access.UserId, token));
        return Ok(await service.ListTemplateItemsAsync(new(), token));
    }

    [HttpGet("by-template/{id:guid}")]
    [Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<SalaryTemplateItemDto[]> ByParent(Guid id, CancellationToken token) =>
        service.ListTemplateItemsAsync(new() { SalaryTemplateId = id }, token);

    [HttpGet("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryTemplateItemDto> Get(Guid id, CancellationToken token) => service.GetTemplateItemAsync(id, token);

    [HttpPost]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<ActionResult<SalaryTemplateItemDto>> Create(SaveSalaryTemplateItemRequest request, CancellationToken token)
    {
        var saved = await service.SaveTemplateItemAsync(null, request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryTemplateItemDto> Update(Guid id, SaveSalaryTemplateItemRequest request, CancellationToken token) =>
        service.SaveTemplateItemAsync(id, request, token);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeleteTemplateItemAsync(id, token);
        return NoContent();
    }

    [HttpPost("export")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryTemplateItemDto[]> Export(PayrollSearchRequest request, CancellationToken token) =>
        service.ListTemplateItemsAsync(request, token);
}
