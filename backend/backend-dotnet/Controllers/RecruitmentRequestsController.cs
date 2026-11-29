using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.StaffManagement)]
[Route("api/recruitment-requests")]
public sealed class RecruitmentRequestsController(RecruitmentRequestService requests) : ControllerBase
{
    [HttpPost("search")]
    public Task<PageResponse<RecruitmentRequestDto>> Search(RecruitmentSearchRequest request, CancellationToken token) =>
        requests.SearchAsync(request, token);

    [HttpPost("export")]
    public Task<IReadOnlyList<RecruitmentRequestDto>> Export(RecruitmentSearchRequest request, CancellationToken token) =>
        requests.ExportAsync(request, token);

    [HttpGet("all"), AllowAnonymous]
    public async Task<IActionResult> All(CancellationToken token)
    {
        Response.Headers.CacheControl = "private, no-store";
        if (User.Identity?.IsAuthenticated == true && PersonnelAccess.From(User).CanManage)
            return Ok(await requests.ExportAsync(new(), token));
        return Ok(await requests.PublicOptionsAsync(token));
    }

    [HttpGet("{id:guid}")]
    public Task<RecruitmentRequestDto> GetById(Guid id, CancellationToken token) => requests.GetAsync(id, token);

    [HttpPost]
    public async Task<ActionResult<RecruitmentRequestDto>> Create(SaveRecruitmentRequest request, CancellationToken token)
    {
        var item = await requests.SaveAsync(null, request, token);
        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPut("{id:guid}")]
    public Task<RecruitmentRequestDto> Update(Guid id, SaveRecruitmentRequest request, CancellationToken token) =>
        requests.SaveAsync(id, request, token);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await requests.DeleteAsync(id, token);
        return NoContent();
    }
}
