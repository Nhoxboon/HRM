using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize]
[Route("api/roles")]
public sealed class RolesController(RoleService roles) : ControllerBase
{
    [HttpGet, Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PageResponse<RoleDto>> Get([FromQuery] AccountSearchRequest request, CancellationToken cancellationToken) =>
        roles.SearchAsync(request, cancellationToken);

    [HttpPost("search"), HttpPost("paging"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PageResponse<RoleDto>> Search(AccountSearchRequest request, CancellationToken cancellationToken) =>
        roles.SearchAsync(request, cancellationToken);

    [HttpGet("all"), Authorize(Roles = HrmRoles.All)]
    public Task<IReadOnlyList<RoleDto>> GetAll(CancellationToken cancellationToken) => roles.GetAllAsync(cancellationToken);

    [HttpGet("{id}"), Authorize(Roles = HrmRoles.AdminManager)]
    public Task<RoleDto> GetById(Guid id, CancellationToken cancellationToken) => roles.GetAsync(id, cancellationToken);

    [HttpPost("export"), Authorize(Roles = HrmRoles.AdminManager)]
    public Task<IReadOnlyList<RoleDto>> Export(AccountSearchRequest request, CancellationToken cancellationToken) =>
        roles.ExportAsync(request, cancellationToken);

    [HttpPost, Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<ActionResult<RoleDto>> Create(SaveRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await roles.SaveAsync(null, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = role.Id }, role);
    }

    [HttpPut("{id}"), Authorize(Roles = HrmRoles.AdminManager)]
    public Task<RoleDto> Update(Guid id, SaveRoleRequest request, CancellationToken cancellationToken) =>
        roles.SaveAsync(id, request, cancellationToken);

    [HttpDelete("{id}"), Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await roles.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
