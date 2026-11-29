using backend_dotnet.Contracts;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/public/candidates")]
public sealed class PublicCandidatesController(CandidateService candidates, FileService files) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CandidateApplicationDto>> Create(CandidateApplicationRequest request, CancellationToken token)
    {
        var item = await candidates.SavePublicAsync(null, request, token);
        return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
    }

    [HttpGet("{id:guid}")]
    public Task<CandidateApplicationDto> GetById(Guid id, CancellationToken token) => candidates.GetPublicAsync(id, token);

    [HttpPut("{id:guid}")]
    public Task<CandidateApplicationDto> Update(Guid id, CandidateApplicationRequest request, CancellationToken token) =>
        candidates.SavePublicAsync(id, request, token);

    [HttpPost("verify")]
    public Task<CandidateApplicationDto> Verify(VerifyCandidateRequest request, CancellationToken token) =>
        candidates.VerifyAsync(request, token);

    [HttpPost("upload-cv")]
    [RequestSizeLimit(FileService.MaxUploadRequestBytes)]
    public async Task<CandidateCvDto> UploadCv(IFormFile? file, CancellationToken token)
    {
        var cv = await files.UploadPublicCvAsync(file ?? throw new PersonnelValidationException("Cần chọn tệp CV."), token);
        return new CandidateCvDto(cv.CvAccessId!.Value, cv.Name, cv.ContentType);
    }
}
