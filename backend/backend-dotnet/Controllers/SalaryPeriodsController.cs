using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/salary-periods")]
[Authorize(Roles = HrmRoles.StaffManagement)]
public sealed class SalaryPeriodsController(PayrollCatalogService service) : ControllerBase
{
    [HttpPost("search")]
    public Task<PageResponse<SalaryPeriodDto>> Search(PayrollSearchRequest request, CancellationToken token) =>
        service.SearchPeriodsAsync(request, token);

    [HttpGet]
    public Task<PageResponse<SalaryPeriodDto>> List([FromQuery] PayrollSearchRequest request, CancellationToken token) =>
        service.SearchPeriodsAsync(request, token);

    [HttpGet("all")]
    public Task<SalaryPeriodDto[]> All(CancellationToken token) => service.ListPeriodsAsync(new(), token);

    [HttpGet("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryPeriodDto> Get(Guid id, CancellationToken token) => service.GetPeriodAsync(id, token);

    [HttpPost]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<ActionResult<SalaryPeriodDto>> Create(SaveSalaryPeriodRequest request, CancellationToken token)
    {
        var saved = await service.SavePeriodAsync(null, request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryPeriodDto> Update(Guid id, SaveSalaryPeriodRequest request, CancellationToken token) =>
        service.SavePeriodAsync(id, request, token);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeletePeriodAsync(id, token);
        return NoContent();
    }

    [HttpPost("export")]
    [Authorize(Roles = HrmRoles.AdminManager)]
    public Task<SalaryPeriodDto[]> Export(PayrollSearchRequest request, CancellationToken token) =>
        service.ListPeriodsAsync(request, token);
}
