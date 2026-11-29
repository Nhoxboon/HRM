using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.All)]
[Route("api/positions")]
public sealed class PositionsController(PositionService positions) : ControllerBase
{
    [HttpGet]
    public Task<PageResponse<PositionDto>> Get([FromQuery] PositionSearchRequest request, CancellationToken cancellationToken) =>
        positions.SearchAsync(request, cancellationToken);

    [HttpPost("search"), HttpPost("paging")]
    public Task<PageResponse<PositionDto>> Search(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PositionSearchRequest? request,
        CancellationToken cancellationToken) => positions.SearchAsync(request ?? new(), cancellationToken);

    [HttpGet("all"), AllowAnonymous]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "private, no-store";
        if (User.Identity?.IsAuthenticated == true)
            return Ok(await positions.GetAllAsync(null, cancellationToken));
        return Ok(await positions.PublicOptionsAsync(cancellationToken));
    }

    [HttpGet("department/{departmentId}")]
    public Task<IReadOnlyList<PositionDto>> GetByDepartment(Guid departmentId, CancellationToken cancellationToken) =>
        positions.GetAllAsync(departmentId, cancellationToken);

    [HttpGet("{id}")]
    public Task<PositionDto> GetById(Guid id, CancellationToken cancellationToken) =>
        positions.GetAsync(id, cancellationToken);

    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<PositionDto>> Create(SavePositionRequest request, CancellationToken cancellationToken)
    {
        var position = await positions.SaveAsync(null, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = position.Id }, position);
    }

    [HttpPut("{id}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PositionDto> Update(Guid id, SavePositionRequest request, CancellationToken cancellationToken) =>
        positions.SaveAsync(id, request, cancellationToken);

    [HttpDelete("{id}"), Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await positions.DeleteAsync(id, cancellationToken);
        return Ok(new { message = "Xóa vị trí thành công" });
    }
}
