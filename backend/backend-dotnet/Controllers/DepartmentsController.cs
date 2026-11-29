using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace backend_dotnet.Controllers;

// Controller: map đường dẫn HTTP đến Service Core và chọn mã phản hồi.
[ApiController]
[Authorize(Roles = HrmRoles.All)]
[Route("api/departments")]
public sealed class DepartmentsController(DepartmentService departments) : ControllerBase
{
    [HttpGet]
    public Task<PageResponse<DepartmentDto>> Get([FromQuery] DepartmentSearchRequest request,
        CancellationToken cancellationToken) => departments.SearchAsync(request, cancellationToken);

    [HttpPost("search")]
    public Task<PageResponse<DepartmentDto>> Search(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DepartmentSearchRequest? request,
        CancellationToken cancellationToken) => departments.SearchAsync(request ?? new(), cancellationToken);

    [HttpPost("paging")]
    public Task<PageResponse<DepartmentDto>> Paging(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DepartmentSearchRequest? request,
        CancellationToken cancellationToken)
    {
        // Route cũ dùng bộ lọc cơ bản và orderBy. Cả hai route dùng chung truy vấn phân trang.
        var legacyRequest = (request ?? new()) with { Code = null, Name = null, SortBy = null, SortDirection = null };
        return departments.SearchAsync(legacyRequest, cancellationToken);
    }

    [HttpGet("all")]
    public Task<IReadOnlyList<DepartmentDto>> GetAll(CancellationToken cancellationToken) =>
        departments.GetAllAsync(cancellationToken);

    [HttpGet("tree")]
    public Task<IReadOnlyList<DepartmentDto>> GetTree(CancellationToken cancellationToken) =>
        departments.GetTreeAsync(cancellationToken);

    [HttpGet("{id}")]
    public Task<DepartmentDto> GetById(Guid id, CancellationToken cancellationToken) =>
        departments.GetAsync(id, cancellationToken);

    [HttpPost, Authorize(Roles = HrmRoles.StaffManagement)]
    public async Task<ActionResult<DepartmentDto>> Create(SaveDepartmentRequest request,
        CancellationToken cancellationToken)
    {
        var department = await departments.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = department.Id }, department);
    }

    [HttpPut("{id}"), Authorize(Roles = HrmRoles.StaffManagement)]
    public Task<DepartmentDto> Update(Guid id, SaveDepartmentRequest request, CancellationToken cancellationToken) =>
        departments.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id}"), Authorize(Roles = HrmRoles.AdminManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await departments.DeleteAsync(id, cancellationToken);
        return Ok(new { message = "Xóa phòng ban thành công" });
    }
}
