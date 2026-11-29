using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using backend_dotnet.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.All)]
[Route("api/face-embeddings")]
public sealed class FaceEmbeddingsController(FaceRegistrationService faces, FileLinks links, MinioObjectStore storage)
    : ControllerBase
{
    private PersonnelAccess Access => PersonnelAccess.From(User);

    [HttpPost("search")]
    public Task<PageResponse<FaceRegistrationDto>> Search(FaceRegistrationSearchRequest request, CancellationToken token) =>
        faces.SearchAsync(request, Access, token);

    [HttpGet("person/{personId:guid}")]
    public Task<IReadOnlyList<FaceRegistrationDto>> ForPerson(Guid personId, CancellationToken token) =>
        faces.ForPersonAsync(personId, Access, token);

    [HttpGet("{id:guid}")]
    public Task<FaceRegistrationDto> GetById(Guid id, CancellationToken token) => faces.GetAsync(id, Access, token);

    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<FaceRegistrationDto>> Create(CreateManualFaceRegistrationRequest request,
        CancellationToken token)
    {
        var item = await faces.CreateManualAsync(request, token);
        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpPost("approve/{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<FaceRegistrationDto> Approve(Guid id, CancellationToken token) =>
        faces.UpdateAsync(id, new(null, true, null), User.Identity!.Name!, token);

    [HttpPut("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<FaceRegistrationDto> Update(Guid id, UpdateFaceRegistrationRequest request, CancellationToken token) =>
        faces.UpdateAsync(id, request, User.Identity!.Name!, token);

    [HttpDelete("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await faces.DeleteAsync(id, User.Identity!.Name!, token);
        return NoContent();
    }

    [HttpGet("{id:guid}/image"), AllowAnonymous]
    public async Task<IActionResult> Image(Guid id, [FromQuery] string? ticket, CancellationToken token)
    {
        if (!links.CanViewFaceImage(id, ticket)) return NotFound();
        var image = await faces.GetImageAsync(id, token);
        Response.ContentType = image.ContentType;
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        try
        {
            if (image.UseFaceBucket) await storage.CopyFaceImageAsync(image.Key, Response.Body, token);
            else await storage.CopyToAsync(image.Key, Response.Body, token);
        }
        catch when (!Response.HasStarted)
        {
            Response.Clear();
            throw;
        }
        return new EmptyResult();
    }
}
