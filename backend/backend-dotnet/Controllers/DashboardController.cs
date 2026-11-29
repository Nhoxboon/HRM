using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = HrmRoles.StaffManagement)]
public sealed class DashboardController(DashboardService service) : ControllerBase
{
    [HttpGet("stats/{monthKey?}")]
    public Task<DashboardStatsDto> GetStats(string? monthKey, CancellationToken token) =>
        service.GetStatsAsync(monthKey, token);

    [HttpPost("sync/{monthKey?}")]
    [Authorize(Roles = HrmRoles.Admin)]
    public Task<DashboardSyncDto> Refresh(string? monthKey, CancellationToken token) =>
        service.RefreshAsync(monthKey, token);
}
