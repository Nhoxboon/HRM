using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/salary-result-items")]
[Authorize(Roles = HrmRoles.StaffManagement)]
public sealed class SalaryResultItemsController(PayrollResultService service) : ControllerBase
{
    [HttpPost("search")]
    public Task<PageResponse<SalaryResultItemDto>> Search(PayrollSearchRequest request, CancellationToken token) =>
        service.SearchItemsAsync(request, token);

    [HttpGet("all")]
    public Task<SalaryResultItemDto[]> All(CancellationToken token) => service.ListItemsAsync(new(), token);

    [HttpGet("by-salary-result/{id:guid}")]
    public Task<SalaryResultItemDto[]> ByParent(Guid id, CancellationToken token) =>
        service.ListItemsAsync(new() { SalaryResultId = id }, token);

    [HttpGet("{id:guid}")]
    public Task<SalaryResultItemDto> Get(Guid id, CancellationToken token) => service.GetItemAsync(id, token);

    [HttpPost]
    public async Task<ActionResult<SalaryResultItemDto>> Create(SaveSalaryResultItemRequest request, CancellationToken token)
    {
        var saved = await service.SaveItemAsync(null, request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    [HttpPut("{id:guid}")]
    public Task<SalaryResultItemDto> Update(Guid id, SaveSalaryResultItemRequest request, CancellationToken token) =>
        service.SaveItemAsync(id, request, token);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeleteItemAsync(id, token);
        return NoContent();
    }

    [HttpPost("export")]
    public Task<SalaryResultItemDto[]> Export(PayrollSearchRequest request, CancellationToken token) =>
        service.ListItemsAsync(request, token);
}
