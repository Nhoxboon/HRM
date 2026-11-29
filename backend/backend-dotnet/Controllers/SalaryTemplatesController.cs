using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/salary-templates")]
[Authorize(Roles = HrmRoles.StaffManagement)]
public sealed class SalaryTemplatesController(PayrollCatalogService service) : ControllerBase
{
    [HttpPost("search")]
    public Task<PageResponse<SalaryTemplateDto>> Search(PayrollSearchRequest request, CancellationToken token) =>
        service.SearchTemplatesAsync(request, token);

    [HttpGet]
    public Task<PageResponse<SalaryTemplateDto>> List([FromQuery] PayrollSearchRequest request, CancellationToken token) =>
        service.SearchTemplatesAsync(request, token);

    [HttpGet("all")]
    public Task<SalaryTemplateDto[]> All(CancellationToken token) => service.ListTemplatesAsync(new(), token);

    [HttpGet("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryTemplateDto> Get(Guid id, CancellationToken token) => service.GetTemplateAsync(id, token);

    [HttpPost]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<ActionResult<SalaryTemplateDto>> Create(SaveSalaryTemplateRequest request, CancellationToken token)
    {
        var saved = await service.SaveTemplateAsync(null, request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryTemplateDto> Update(Guid id, SaveSalaryTemplateRequest request, CancellationToken token) =>
        service.SaveTemplateAsync(id, request, token);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeleteTemplateAsync(id, token);
        return NoContent();
    }

    [HttpPost("export")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryTemplateDto[]> Export(PayrollSearchRequest request, CancellationToken token) =>
        service.ListTemplatesAsync(request, token);
}
