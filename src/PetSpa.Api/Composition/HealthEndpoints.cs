// Đăng ký tuyến kiểm tra tình trạng hoạt động của API.
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace PetSpa.Api.Composition;

public static class HealthEndpoints
{
    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho tuyến kiểm tra tình trạng hoạt động của API.
    public static void MapHealthEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).AllowAnonymous();
        app.MapHealthChecks("/health/ready").AllowAnonymous();
    }
}

internal sealed class PostgreSqlReadinessCheck(string connectionString) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        await command.ExecuteScalarAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
