using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

// Controller: mỗi action khai báo danh sách vai trò tương ứng với endpoint của React.
[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(UserService users) : ControllerBase
{
    [HttpGet, Authorize(Roles = HrmRoles.AdminManager)]
    public Task<PageResponse<UserDto>> Get([FromQuery] AccountSearchRequest request, CancellationToken cancellationToken) =>
        users.SearchAsync(request, cancellationToken);

    [HttpPost("search"), HttpPost("paging"), Authorize(Roles = HrmRoles.AdminManager)]
    public Task<PageResponse<UserDto>> Search(AccountSearchRequest request, CancellationToken cancellationToken) =>
        users.SearchAsync(request, cancellationToken);

    [HttpGet("all"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<IReadOnlyList<UserDto>> GetAll(CancellationToken cancellationToken) => users.GetAllAsync(cancellationToken);

    [HttpGet("{id}"), Authorize(Roles = HrmRoles.AdminManager)]
    public Task<UserDto> GetById(Guid id, CancellationToken cancellationToken) => users.GetAsync(id, cancellationToken);

    [HttpPost("export"), Authorize(Roles = HrmRoles.AdminManager)]
    public Task<IReadOnlyList<UserDto>> Export(AccountSearchRequest request, CancellationToken cancellationToken) =>
        users.ExportAsync(request, cancellationToken);

    [HttpPost, Authorize(Roles = HrmRoles.Admin)]
    public async Task<ActionResult<UserDto>> Create(SaveUserRequest request, CancellationToken cancellationToken)
    {
        var user = await users.SaveAsync(null, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    [HttpPut("{id}"), Authorize(Roles = HrmRoles.Admin)]
    public Task<UserDto> Update(Guid id, SaveUserRequest request, CancellationToken cancellationToken) =>
        users.SaveAsync(id, request, cancellationToken);

    [HttpDelete("{id}"), Authorize(Roles = HrmRoles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await users.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("update-password"), Authorize(Roles = HrmRoles.All)]
    public Task<UserDto> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        users.ChangePasswordAsync(Guid.Parse(User.FindFirst(JwtAuthentication.UserId)!.Value), request, cancellationToken);
}
