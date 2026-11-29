using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/salary-results")]
[Authorize(Roles = HrmRoles.StaffManagement)]
public sealed class SalaryResultsController(PayrollResultService service, PayrollCalculationService calculation) : ControllerBase
{
    [HttpPost("search")]
    public Task<PageResponse<SalaryResultDto>> Search(PayrollSearchRequest request, CancellationToken token) =>
        service.SearchResultsAsync(request, token);

    [HttpGet("all")]
    public Task<SalaryResultDto[]> All(CancellationToken token) => service.ListResultsAsync(new(), token);

    [HttpGet("{id:guid}")]
    public Task<SalaryResultDto> Get(Guid id, CancellationToken token) => service.GetResultAsync(id, token);

    [HttpPost]
    public async Task<ActionResult<SalaryResultDto>> Create(SaveSalaryResultRequest request, CancellationToken token)
    {
        var saved = await service.SaveResultAsync(null, request, token);
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
    }

    [HttpPut("{id:guid}")]
    public Task<SalaryResultDto> Update(Guid id, SaveSalaryResultRequest request, CancellationToken token) =>
        service.SaveResultAsync(id, request, token);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await service.DeleteResultAsync(id, token);
        return NoContent();
    }

    [HttpPost("export")]
    public Task<SalaryResultDto[]> Export(PayrollSearchRequest request, CancellationToken token) =>
        service.ListResultsAsync(request, token);

    [HttpPost("calculate")]
    public Task<CalculateSalaryResponse> Calculate(CalculateSalaryRequest request, CancellationToken token) =>
        calculation.CalculateOneAsync(request, token);

    [HttpPost("calculate-all")]
    public Task<IReadOnlyList<CalculateSalaryResponse>> CalculateAll(CalculateSalaryRequest request, CancellationToken token) =>
        calculation.CalculateAllAsync(request, token);
}
