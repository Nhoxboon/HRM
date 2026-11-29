using backend_dotnet.Contracts;
using backend_dotnet.Security;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace backend_dotnet.Controllers;

// Controller: login cho phép truy cập công khai. /me lấy ID từ token đã xác thực.
[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting(JwtAuthentication.LoginRateLimit)]
    [HttpPost("login")]
    public Task<AuthResponse> Login(LoginRequest request, CancellationToken cancellationToken) =>
        auth.LoginAsync(request, cancellationToken);

    [Authorize]
    [HttpGet("me")]
    public Task<AuthResponse> Me(CancellationToken cancellationToken) =>
        auth.GetCurrentAsync(Guid.Parse(User.FindFirst(JwtAuthentication.UserId)!.Value), cancellationToken);
}
