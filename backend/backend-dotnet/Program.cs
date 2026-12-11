using backend_dotnet.Contracts;
using backend_dotnet.Controllers;
using backend_dotnet.Data;
using backend_dotnet.Messaging;
using backend_dotnet.Repositories;
using backend_dotnet.Security;
using backend_dotnet.Services;
using backend_dotnet.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

const string readinessTag = "ready";
var seedAccounts = args.Contains("--seed-auth-users", StringComparer.Ordinal);
var prepareFaceBucket = args.Contains("--prepare-face-bucket", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg is not ("--seed-auth-users" or "--prepare-face-bucket")).ToArray());

// Mỗi request hoặc worker scope dùng chung một DbContext cho các repository và unit of work.
var connectionString = builder.Configuration.GetConnectionString("HrmDatabase");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Cần cấu hình ConnectionStrings:HrmDatabase bằng .NET User Secrets hoặc biến môi trường.");
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddDbContext<HrmDbContext>(options => options.UseNpgsql(connectionString, postgres =>
    postgres.MigrationsHistoryTable("__EFMigrationsHistory", HrmDbContext.Schema)));
builder.Services.AddHrmRepositories();
builder.Services.AddHealthChecks()
    .AddCheck("postgresql", new PostgresHealthCheck(connectionString), tags: [readinessTag],
        timeout: TimeSpan.FromSeconds(PostgresHealthCheck.TimeoutSeconds));
builder.Services.AddScoped<DepartmentService>();
builder.Services.AddScoped<PositionService>();
builder.Services.AddScoped<SystemConfigService>();
builder.Services.AddScoped<PersonService>();
builder.Services.AddScoped<CertificateService>();
builder.Services.AddScoped<StaffService>();
builder.Services.AddScoped<LabourAgreementService>();
builder.Services.AddScoped<RecruitmentRequestService>();
builder.Services.AddScoped<CandidateService>();
builder.Services.AddScoped<WorkScheduleService>();
builder.Services.Configure<AttendanceAbsenceOptions>(builder.Configuration.GetSection("AttendanceAbsence"));
builder.Services.AddHostedService<AttendanceAbsenceWorker>();
builder.Services.AddScoped<FaceRegistrationService>();
builder.Services.AddScoped<PayrollCatalogService>();
builder.Services.AddScoped<PayrollResultService>();
builder.Services.AddScoped<PayrollCalculationService>();
builder.Services.AddScoped<SalaryNotificationService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddOptions<SalaryMailOptions>().Bind(builder.Configuration.GetSection("SalaryMail"))
    .Validate(options => options.IsValid(), "Cấu hình SMTP cho SalaryMail không hợp lệ.")
    .ValidateOnStart();
builder.Services.AddHostedService<SalaryEmailWorker>();
builder.Services.AddOptions<AiRabbitOptions>().Bind(builder.Configuration.GetSection("RabbitMq"))
    .Validate(options => options.IsValid(), "Cần cấu hình RabbitMq:Uri khi bật tích hợp AI.")
    .ValidateOnStart();
builder.Services.AddHostedService<AiRabbitWorker>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<FileService>();
builder.Services.AddSingleton<PersonnelMapper>();
builder.Services.AddSingleton<MinioObjectStore>();
builder.Services.AddSingleton<FileLinks>();
builder.Services.Configure<MinioSettings>(builder.Configuration.GetSection("Minio"));
builder.Services.Configure<FileLinkSettings>(builder.Configuration.GetSection("Files"));
builder.Services.AddDataProtection().SetApplicationName("HRM-AI");
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<RoleService>();
builder.Services.AddScoped<UserRoleService>();
builder.Services.AddHrmAuthentication(builder.Configuration);

builder.Services.AddControllers(options => options.Filters.Add<ApiExceptionFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new CalendarDateConverter()))
    .ConfigureApiBehaviorOptions(options =>
    {
        // React đọc `error` hoặc `message` khi request thất bại.
        options.InvalidModelStateResponseFactory = context =>
        {
            var error = context.ModelState.Values.SelectMany(value => value.Errors)
                .Select(item => item.ErrorMessage)
                .FirstOrDefault(message => !string.IsNullOrEmpty(message));

            return new BadRequestObjectResult(new { error = error ?? "Dữ liệu yêu cầu không hợp lệ." });
        };
    });
builder.Services.AddOpenApi();

var app = builder.Build();

if (prepareFaceBucket)
{
    await app.Services.GetRequiredService<MinioObjectStore>().PrepareFaceBucketAsync(app.Lifetime.ApplicationStopping);
    Console.WriteLine("Bucket lưu ảnh khuôn mặt đã sẵn sàng.");
    await app.DisposeAsync();
    return;
}

if (seedAccounts)
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("Lệnh tạo tài khoản mẫu chỉ chạy trong môi trường Development.");

    var count = await DemoAccounts.CreateAsync(app.Services, app.Configuration, app.Lifetime.ApplicationStopping);
    Console.WriteLine($"Đã tạo {count} tài khoản mẫu.");
    await app.DisposeAsync();
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Xác thực tạo ClaimsPrincipal trước khi middleware kiểm tra quyền của endpoint.
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
    .WithMetadata(new HttpMethodMetadata([HttpMethods.Get])).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(readinessTag) })
    .WithMetadata(new HttpMethodMetadata([HttpMethods.Get])).AllowAnonymous();
app.MapControllers().RequireAuthorization();
app.Run();
