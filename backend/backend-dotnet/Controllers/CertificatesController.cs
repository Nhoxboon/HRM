using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Authorize(Roles = HrmRoles.All)]
[Route("api/certificates")]
public sealed class CertificatesController(CertificateService certificates) : ControllerBase
{
    private PersonnelAccess Access => PersonnelAccess.From(User);

    [HttpGet]
    public Task<PageResponse<CertificateDto>> Get([FromQuery] CertificateSearchRequest request, CancellationToken token) =>
        certificates.SearchAsync(request, Access, token);

    [HttpPost("search")]
    public Task<PageResponse<CertificateDto>> Search(CertificateSearchRequest request, CancellationToken token) =>
        certificates.SearchAsync(request, Access, token);

    [HttpGet("all")]
    public Task<IReadOnlyList<CertificateDto>> All(CancellationToken token) => certificates.GetAllAsync(Access, token);

    [HttpGet("{id:guid}")]
    public Task<CertificateDto> GetById(Guid id, CancellationToken token) => certificates.GetAsync(id, Access, token);

    [HttpPost("export")]
    public Task<IReadOnlyList<CertificateDto>> Export(CertificateSearchRequest request, CancellationToken token) =>
        certificates.ExportAsync(request, Access, token);

    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<CertificateDto>> Create(SaveCertificateRequest request, CancellationToken token)
    {
        var certificate = await certificates.SaveAsync(null, request, token);
        return CreatedAtAction(nameof(GetById), new { id = certificate.Id }, certificate);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<CertificateDto> Update(Guid id, SaveCertificateRequest request, CancellationToken token) =>
        certificates.SaveAsync(id, request, token);

    [HttpDelete("{id:guid}"), Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        await certificates.DeleteAsync(id, token);
        return NoContent();
    }
}
