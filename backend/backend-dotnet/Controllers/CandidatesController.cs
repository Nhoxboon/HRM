using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.StaffManagement)]
[Route("api/candidates")]
public sealed class CandidatesController(CandidateService candidates) : ControllerBase
{
    [HttpPost("search"), HttpPost("paging")]
    public Task<PageResponse<CandidateDto>> Search(CandidateSearchRequest request, CancellationToken token) =>
        candidates.SearchAsync(request, token);

    [HttpPost("export")]
    public Task<IReadOnlyList<CandidateDto>> Export(CandidateSearchRequest request, CancellationToken token) =>
        candidates.ExportAsync(request, token);

    [HttpGet("all")]
    public Task<IReadOnlyList<CandidateDto>> All(CancellationToken token) => candidates.ExportAsync(new(), token);

    [HttpGet("{id:guid}")]
    public Task<CandidateDto> GetById(Guid id, CancellationToken token) => candidates.GetAsync(id, token);

    [HttpPost]
    public async Task<ActionResult<CandidateDto>> Create(SaveCandidateRequest request, CancellationToken token)
    {
        var item = await candidates.SaveAsync(null, request, token);
        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPut("{id:guid}")]
    public Task<CandidateDto> Update(Guid id, SaveCandidateRequest request, CancellationToken token) =>
        candidates.SaveAsync(id, request, token);

    [HttpPut("{id:guid}/score")]
    public Task<CandidateDto> Score(Guid id, CandidateScoreRequest request, CancellationToken token) =>
        candidates.UpdateScoreAsync(id, request.Score!.Value, token);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await candidates.DeleteAsync(id, token);
        return Ok(new { message = "Đã xóa hồ sơ ứng viên." });
    }
}
