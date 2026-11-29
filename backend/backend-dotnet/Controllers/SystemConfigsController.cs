using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace backend_dotnet.Controllers;

// Quyền Admin áp dụng cho toàn bộ API cấu hình, kể cả khi đọc theo key.
[ApiController]
[Authorize(Roles = HrmRoles.Admin)]
[Route("api/system-configs")]
public sealed class SystemConfigsController(SystemConfigService configs) : ControllerBase
{
    [HttpGet]
    public Task<PageResponse<SystemConfigDto>> Get([FromQuery] SystemConfigSearchRequest request,
        CancellationToken cancellationToken) => configs.SearchAsync(request, cancellationToken);

    [HttpPost("search")]
    public Task<PageResponse<SystemConfigDto>> Search(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SystemConfigSearchRequest? request,
        CancellationToken cancellationToken) => configs.SearchAsync(request ?? new(), cancellationToken);

    [HttpGet("all")]
    public Task<IReadOnlyList<SystemConfigDto>> GetAll(CancellationToken cancellationToken) =>
        configs.GetAllAsync(cancellationToken);

    [HttpGet("key/{configKey}")]
    public Task<SystemConfigDto> GetByKey(string configKey, CancellationToken cancellationToken) =>
        configs.GetByKeyAsync(configKey, cancellationToken);

    [HttpGet("{id}")]
    public Task<SystemConfigDto> GetById(Guid id, CancellationToken cancellationToken) =>
        configs.GetAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<SystemConfigDto>> Create(SaveSystemConfigRequest request,
        CancellationToken cancellationToken)
    {
        var config = await configs.SaveAsync(null, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = config.Id }, config);
    }

    [HttpPut("{id}")]
    public Task<SystemConfigDto> Update(Guid id, SaveSystemConfigRequest request, CancellationToken cancellationToken) =>
        configs.SaveAsync(id, request, cancellationToken);

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await configs.DeleteAsync(id, cancellationToken);
        return Ok(new { message = "Xóa cấu hình thành công" });
    }
}
