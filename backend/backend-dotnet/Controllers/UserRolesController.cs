using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize]
[Route("api/user-roles")]
public sealed class UserRolesController(UserRoleService roles) : ControllerBase
{
    [HttpPost("search"), HttpPost("paging"), Authorize(Roles = HrmRoles.AdminManager)]
    public Task<PageResponse<UserRoleDto>> Search(AccountSearchRequest request, CancellationToken cancellationToken) =>
        roles.SearchAsync(request, cancellationToken);

    [HttpPost, Authorize(Roles = HrmRoles.Admin)]
    public async Task<ActionResult<UserRoleDto>> Grant(AssignRoleRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await roles.GrantAsync(request, cancellationToken));

    [HttpDelete("{id}"), Authorize(Roles = HrmRoles.Admin)]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        await roles.RevokeAsync(id, cancellationToken);
        return NoContent();
    }
}
