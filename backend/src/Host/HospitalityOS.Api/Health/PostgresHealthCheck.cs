using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace HospitalityOS.Api.Health;

/// <summary>
/// Readiness check: the database accepts connections and answers a trivial query.
/// Hand-written on purpose (a few lines) instead of a third-party health check package.
/// </summary>
internal sealed class PostgresHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException or OperationCanceledException)
        {
            // Exception details stay in the server log/trace; the response body only says "Unhealthy".
            return new HealthCheckResult(context.Registration.FailureStatus, "Database is not reachable.", ex);
        }
    }
}
