using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/labour-agreements")]
[Authorize(Roles = HrmRoles.StaffManagement)]
public sealed class LabourAgreementsController(LabourAgreementService agreements) : ControllerBase
{
    [HttpPost("search"), HttpPost("paging")]
    public Task<PageResponse<LabourAgreementDto>> Search(LabourAgreementSearchRequest request, CancellationToken token) =>
        agreements.SearchAsync(request, token);

    [HttpPost("export")]
    public Task<IReadOnlyList<LabourAgreementDto>> Export(LabourAgreementSearchRequest request, CancellationToken token) =>
        agreements.ExportAsync(request, token);

    [HttpGet("all")]
    public Task<IReadOnlyList<LabourAgreementDto>> All(CancellationToken token) => agreements.ExportAsync(new(), token);

    [HttpGet("{id:guid}")]
    public Task<LabourAgreementDto> GetById(Guid id, CancellationToken token) => agreements.GetAsync(id, token);

    [HttpPost]
    public async Task<ActionResult<LabourAgreementDto>> Create(SaveLabourAgreementRequest request, CancellationToken token)
    {
        var item = await agreements.SaveAsync(null, request, token);
        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPut("{id:guid}")]
    public Task<LabourAgreementDto> Update(Guid id, SaveLabourAgreementRequest request, CancellationToken token) =>
        agreements.SaveAsync(id, request, token);

    [HttpDelete("{id:guid}"), Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await agreements.DeleteAsync(id, token);
        return NoContent();
    }
}
