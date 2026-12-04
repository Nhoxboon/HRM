using System.Threading.RateLimiting;
using gateway_dotnet;
using gateway_dotnet.Security;
using Microsoft.AspNetCore.RateLimiting;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

// CORS chạy trên cổng mà trình duyệt gọi. Dịch vụ nội bộ tiếp tục xử lý nghiệp vụ và quyền.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()
    .AllowCredentials().WithExposedHeaders("Authorization").SetPreflightMaxAge(TimeSpan.FromHours(1))));
builder.Services.AddGatewayAuthentication(builder.Configuration);

// Giới hạn các thao tác công khai tại Gateway, nơi còn thấy địa chỉ kết nối của trình duyệt.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, token) => new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
        new { message = "Có quá nhiều yêu cầu. Vui lòng thử lại sau." }, token));
    AddPublicLimit(options, "candidate-application", 30, TimeSpan.FromMinutes(1));
    AddPublicLimit(options, "candidate-verification", 8, TimeSpan.FromMinutes(1));
    AddPublicLimit(options, "candidate-cv", 8, TimeSpan.FromMinutes(10));
});

// YARP đọc đường dẫn, thứ tự khớp route và địa chỉ downstream từ appsettings.json.
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(route => route.AddRequestTransform(request =>
        GatewayHeaders.ApplyAsync(request, route.Route.ClusterId == "ai")));

var app = builder.Build();
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapReverseProxy();
app.Run();

static void AddPublicLimit(RateLimiterOptions options, string name, int limit, TimeSpan window) =>
    options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = window,
            QueueLimit = 0
        }));
