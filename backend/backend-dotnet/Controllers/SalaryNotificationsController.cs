using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend_dotnet.Controllers;

[ApiController]
[Route("api/salary-notifications")]
[Authorize(Roles = HrmRoles.StaffManagement)]
public sealed class SalaryNotificationsController(SalaryNotificationService service) : ControllerBase
{
    [HttpPost("send")]
    public async Task<IActionResult> Send(SendSalaryEmailRequest request, CancellationToken token)
    {
        var queued = await service.QueueAsync(request, token);
        return Ok($"Đã đưa {queued} email thông báo lương vào hàng đợi.");
    }
}
