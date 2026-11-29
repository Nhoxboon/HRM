using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using backend_dotnet.Services;
using backend_dotnet.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.All)]
[Route("api/file-descriptions")]
public sealed class FileDescriptionsController(FileService files, FileLinks links) : ControllerBase
{
    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    [RequestSizeLimit(FileService.MaxUploadRequestBytes)]
    public async Task<FileDescriptionDto> Upload(IFormFile? file, CancellationToken token) =>
        links.Map(await files.UploadAsync(file ?? throw new PersonnelValidationException("Cần chọn tệp."),
            PersonnelAccess.From(User).UserId, token));

    [HttpGet("{id:guid}")]
    public async Task<FileDescriptionDto> Get(Guid id, CancellationToken token) =>
        links.Map(await files.GetAuthorizedAsync(id, PersonnelAccess.From(User), token));

    [HttpGet("{id:guid}/url")]
    public async Task<IActionResult> UrlFor(Guid id, CancellationToken token)
    {
        await files.GetAuthorizedAsync(id, PersonnelAccess.From(User), token);
        return Content(links.Create(id), "text/plain");
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}/view")]
    public async Task<IActionResult> ViewFile(Guid id, [FromQuery] string? ticket, CancellationToken token)
    {
        var file = links.CanView(id, ticket)
            ? await files.GetForViewAsync(id, token)
            : await files.GetCvForViewAsync(id, token);
        return await StreamAsync(file, download: false, token);
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken token) =>
        await StreamAsync(await files.GetAuthorizedAsync(id, PersonnelAccess.From(User), token), download: true, token);

    [HttpDelete("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await files.DeleteAsync(id, token);
        return Ok();
    }

    private async Task<IActionResult> StreamAsync(StoredFile file, bool download, CancellationToken token)
    {
        var inline = !download && (file.ContentType.StartsWith("image/", StringComparison.Ordinal) ||
            file.ContentType == "application/pdf");
        var disposition = new ContentDispositionHeaderValue(inline ? "inline" : "attachment");
        disposition.SetHttpFileName(file.Name);
        Response.ContentType = file.ContentType;
        Response.ContentLength = file.ContentSize;
        Response.Headers.ContentDisposition = disposition.ToString();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers.ContentSecurityPolicy = "sandbox";
        try
        {
            await files.StreamAsync(file, Response.Body, token);
        }
        catch when (!Response.HasStarted)
        {
            Response.Clear();
            throw;
        }
        return new EmptyResult();
    }
}
