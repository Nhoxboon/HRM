using System.Text.Json;
using backend_dotnet.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace gateway_dotnet.Security;

internal static class GatewayAuthentication
{
    private static readonly object AiVerificationUnavailable = new();
    private static readonly object AiStaffRequired = new();

    public static void AddGatewayAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtSettings>().Bind(configuration.GetSection("Jwt"))
            .Validate(value => value.IsValid(), "Gateway cần Jwt:SigningKey dùng chung với backend nghiệp vụ.")
            .ValidateOnStart();
        services.AddHttpClient<AiSessionVerifier>(client =>
        {
            var address = configuration["ReverseProxy:Clusters:hr:Destinations:primary:Address"]
                ?? throw new InvalidOperationException("Cần cấu hình địa chỉ backend HR cho Gateway.");
            client.BaseAddress = new Uri(address.TrimEnd('/') + "/", UriKind.Absolute);
            client.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddAuthorization();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtSettings>>((options, settings) =>
            {
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters = settings.Value.GetValidationParameters();
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = ValidateAiSessionAsync,
                    OnChallenge = WriteChallengeAsync
                };
            });
    }

    private static async Task ValidateAiSessionAsync(TokenValidatedContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api/v1/ai"))
        {
            return; // Các route HR tự kiểm tra quyền và trạng thái tài khoản tại backend.
        }

        var principal = context.Principal;
        try
        {
            var verifier = context.HttpContext.RequestServices.GetRequiredService<AiSessionVerifier>();
            var profile = await verifier.VerifyAsync(context.Request.Headers.Authorization.ToString(),
                context.HttpContext.RequestAborted);
            if (profile is null || !Guid.TryParse(principal?.FindFirst("uid")?.Value, out var userId) ||
                profile.Id != userId || profile.Username != principal?.Identity?.Name ||
                string.IsNullOrEmpty(profile.Username) || profile.Username.Any(char.IsControl) || profile.Roles is null)
            {
                context.Fail("The HR session is no longer valid.");
                return;
            }

            if (profile.StaffId is null &&
                (context.Request.Path.StartsWithSegments("/api/v1/ai/face-registration") ||
                 context.Request.Path.StartsWithSegments("/api/v1/ai/attendance")))
            {
                context.HttpContext.Items[AiStaffRequired] = true;
                context.Fail("An active staff profile is required.");
                return;
            }
            context.HttpContext.Features.Set(profile);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException ||
            (error is OperationCanceledException && !context.HttpContext.RequestAborted.IsCancellationRequested))
        {
            context.HttpContext.Items[AiVerificationUnavailable] = true;
            context.Fail("The HR session could not be verified.");
        }
    }

    private static Task WriteChallengeAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        if (context.HttpContext.Items.ContainsKey(AiStaffRequired))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return context.Response.WriteAsJsonAsync(new { error = "Tài khoản cần có hồ sơ nhân viên đang hoạt động." });
        }
        var unavailable = context.HttpContext.Items.ContainsKey(AiVerificationUnavailable);
        context.Response.StatusCode = unavailable
            ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status401Unauthorized;
        if (!unavailable)
        {
            context.Response.Headers.WWWAuthenticate = "Bearer";
        }

        var message = unavailable ? "Gateway chưa xác minh được phiên đăng nhập với backend HR."
            : "Vui lòng đăng nhập hoặc đăng nhập lại.";
        return context.Response.WriteAsJsonAsync(new { error = message, message });
    }
}
