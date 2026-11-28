using System.Text.Json.Serialization;

namespace backend_dotnet.Contracts;

public sealed record DashboardAdminStats(long TotalUsers);
public sealed record DashboardManagerStats(long TotalDepartments, long TotalSalaryTemplates);
public sealed record DashboardHrStats(long TotalEmployees, long OpenPositions, long CompletedAttendance);

public sealed record DashboardStatsDto(string Id, DashboardAdminStats AdminStats,
    DashboardManagerStats ManagerStats, DashboardHrStats HrStats);

// POST /sync từng trả tên trường snake_case, còn GET /stats trả camelCase.
public sealed record DashboardSyncDto(
    string MonthKey,
    [property: JsonPropertyName("admin_stats")] DashboardSyncedAdminStats AdminStats,
    [property: JsonPropertyName("manager_stats")] DashboardSyncedManagerStats ManagerStats,
    [property: JsonPropertyName("hr_stats")] DashboardSyncedHrStats HrStats,
    string Message);

public sealed record DashboardSyncedAdminStats(
    [property: JsonPropertyName("total_users")] long TotalUsers);
public sealed record DashboardSyncedManagerStats(
    [property: JsonPropertyName("total_departments")] long TotalDepartments,
    [property: JsonPropertyName("total_salary_templates")] long TotalSalaryTemplates);
public sealed record DashboardSyncedHrStats(
    [property: JsonPropertyName("total_employees")] long TotalEmployees,
    [property: JsonPropertyName("open_positions")] long OpenPositions,
    [property: JsonPropertyName("completed_attendance")] long CompletedAttendance);
