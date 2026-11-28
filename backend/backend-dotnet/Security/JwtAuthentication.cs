using System.Security.Claims;
using System.Threading.RateLimiting;
using backend_dotnet.Entities;
using backend_dotnet.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace backend_dotnet.Security;

public static class JwtAuthentication
{
    public const string LoginRateLimit = "login";
    public const string UserId = "uid";
    public const string TokenVersion = "ver";
    public const string Roles = "roles";

    public static void AddHrmAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // DI: JwtSettings nhận giá trị theo môi trường. PasswordHasher và middleware dùng implementation của ASP.NET Core.
        services.AddOptions<JwtSettings>().Bind(configuration.GetSection("Jwt"))
            .Validate(settings => settings.IsValid(), "Jwt:SigningKey phải là Base64 của ít nhất 32 byte ngẫu nhiên.")
            .ValidateOnStart();
        services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddAuthorization();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtSettings>>((options, settings) => ConfigureBearer(options, settings.Value));
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
        });
    }

    private static void ConfigureBearer(JwtBearerOptions options, JwtSettings settings)
    {
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        options.TokenValidationParameters = settings.GetValidationParameters();
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                // Kiểm tra tài khoản và quyền hiện tại để thu hồi vai trò có hiệu lực cả với JWT đã cấp.
                if (context.Principal?.Identity is not ClaimsIdentity identity ||
                    !Guid.TryParse(identity.FindFirst(UserId)?.Value, out var id) ||
                    !Guid.TryParse(identity.FindFirst(TokenVersion)?.Value, out var version))
                {
                    context.Fail("Token identity is invalid.");
                    return;
                }

                var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
                var user = await auth.ValidateSessionAsync(id, version, context.HttpContext.RequestAborted);
                if (user is null)
                {
                    context.Fail("Account or session is no longer valid.");
                    return;
                }

                foreach (var role in identity.FindAll(Roles).ToArray())
                {
                    identity.RemoveClaim(role);
                }

                identity.AddClaims(user.Roles.Select(role => new Claim(Roles, role)));
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = "Bearer";
                const string message = "Vui lòng đăng nhập hoặc đăng nhập lại.";
                return context.Response.WriteAsJsonAsync(new { error = message, message });
            },
            OnForbidden = context =>
            {
                const string message = "Bạn không có quyền thực hiện thao tác này.";
                return context.Response.WriteAsJsonAsync(new { error = message, message });
            }
        };
    }
}
