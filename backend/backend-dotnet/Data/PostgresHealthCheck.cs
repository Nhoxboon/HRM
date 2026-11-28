using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace backend_dotnet.Data;

internal sealed class PostgresHealthCheck(string connectionString) : IHealthCheck
{
    public const int TimeoutSeconds = 3;

    // Kết nối health check dùng cùng database và có giới hạn riêng cho lúc mở kết nối lẫn lúc chạy SQL.
    private readonly string probeConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
    {
        Timeout = TimeoutSeconds,
        CommandTimeout = TimeoutSeconds,
        CancellationTimeout = -1,
        MinPoolSize = 0,
        MaxPoolSize = 2
    }.ConnectionString;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        // Câu lệnh chỉ đọc xác nhận PostgreSQL phản hồi cả khi dùng kết nối từ pool.
        await using var connection = new NpgsqlConnection(probeConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        await command.ExecuteScalarAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
