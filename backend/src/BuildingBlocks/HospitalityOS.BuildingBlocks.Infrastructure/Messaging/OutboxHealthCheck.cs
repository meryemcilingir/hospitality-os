using HospitalityOS.BuildingBlocks.Time;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Readiness detail: <c>Degraded</c> (still HTTP 200) when a due message has waited longer than
/// <see cref="OutboxOptions.MaxLag"/> or failed messages wait for a replay; never <c>Unhealthy</c>, because delivery lag
/// must not take the API out of rotation. Status only — no ids, types or tenants in the answer.
/// </summary>
internal sealed class OutboxHealthCheck(PlatformDataSource platform, MessagingRegistry registry, IOptions<OutboxOptions> options, IClock clock)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        TimeSpan? lag = null;
        var failed = 0L;
        await using var connection = await platform.DataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        foreach (var schema in registry.OutboxSchemas)
        {
#pragma warning disable CA2100 // Quoted schema of a registered module.
            await using var command = new NpgsqlCommand(
                $"""
                SELECT min(next_attempt_at) FILTER (WHERE status IN ('Pending', 'Processing')),
                       count(*) FILTER (WHERE status = 'Failed')
                FROM {MessagingSql.Quote(schema)}.outbox_messages
                """,
                connection);
#pragma warning restore CA2100
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            if (!reader.IsDBNull(0))
            {
                var waiting = clock.UtcNow - reader.GetFieldValue<DateTimeOffset>(0);
                lag = lag is null || waiting > lag ? waiting : lag;
            }

            failed += reader.GetInt64(1);
        }

        return (lag > options.Value.MaxLag || failed > 0)
            ? HealthCheckResult.Degraded("Outbox delivery is lagging or has failed messages.")
            : HealthCheckResult.Healthy();
    }
}
