using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.All)]
[Route("api/persons")]
public sealed class PersonsController(PersonService persons) : ControllerBase
{
    private PersonnelAccess Access => PersonnelAccess.From(User);

    [HttpGet]
    public Task<PageResponse<PersonDto>> Get([FromQuery] PersonSearchRequest request, CancellationToken token) =>
        persons.SearchAsync(request, Access, token);

    [HttpPost("search")]
    public Task<PageResponse<PersonDto>> Search(PersonSearchRequest request, CancellationToken token) =>
        persons.SearchAsync(request, Access, token);

    [HttpGet("all")]
    public Task<IReadOnlyList<PersonDto>> All(CancellationToken token) => persons.GetAllAsync(Access, token);

    [HttpGet("{id:guid}")]
    public Task<PersonDto> GetById(Guid id, CancellationToken token) => persons.GetAsync(id, Access, token);

    [HttpPost("export"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<IReadOnlyList<PersonDto>> Export(PersonSearchRequest request, CancellationToken token) =>
        persons.ExportAsync(request, Access, token);

    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<PersonDto>> Create(PersonFields request, CancellationToken token)
    {
        var person = await persons.SaveAsync(null, request, token);
        return CreatedAtAction(nameof(GetById), new { id = person.Id }, person);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<PersonDto> Update(Guid id, PersonFields request, CancellationToken token) =>
        persons.SaveAsync(id, request, token);

    [HttpDelete("{id:guid}"), Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await persons.DeleteAsync(id, token);
        return NoContent();
    }

    [HttpGet("current"), HttpGet("me")]
    public async Task<IActionResult> Current(CancellationToken token) =>
        new JsonResult(await persons.GetCurrentAsync(Access.UserId, token));

    [HttpPut("me")]
    public Task<PersonDto> UpdateCurrent(ProfileFields request, CancellationToken token) =>
        persons.UpdateCurrentAsync(Access.UserId, request, token);

    [HttpPost("me/avatar")]
    [RequestSizeLimit(FileService.MaxAvatarBytes + 64 * 1024)]
    public Task<PersonDto> UploadAvatar(IFormFile? file, CancellationToken token) =>
        persons.UploadAvatarAsync(Access.UserId, file ?? throw new PersonnelValidationException("Cần chọn ảnh đại diện."), token);
}
