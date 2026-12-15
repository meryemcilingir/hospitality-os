using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Observability;
using HospitalityOS.BuildingBlocks.Time;
using Microsoft.AspNetCore.Http;
using Npgsql;
using NpgsqlTypes;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Auditing;

/// <summary>
/// <see cref="ISecurityEventLog"/> on the application role: a short transaction of its own sets <c>app.tenant_id</c> to
/// the event's tenant (or none) so the RLS check of <c>audit.security_events</c> accepts the row; the role can insert
/// but never read, change or delete these rows.
/// </summary>
internal sealed class SecurityEventLog(NpgsqlDataSource dataSource, IHttpContextAccessor http, ICorrelationContext correlation, IClock clock) : ISecurityEventLog
{
    public async Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(securityEvent);
        var request = http.HttpContext;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT set_config('app.tenant_id', coalesce(@tenant::text, ''), true);
            INSERT INTO audit.security_events (id, occurred_at, kind, outcome, user_id, tenant_id, ip, user_agent, correlation_id)
            VALUES (@id, @at, @kind, @outcome, @user, @tenant, @ip, @agent, @correlation);
            """,
            connection,
            transaction);
        var now = clock.UtcNow;
        command.Parameters.AddWithValue("id", Guid.CreateVersion7(now));
        command.Parameters.AddWithValue("at", now);
        command.Parameters.AddWithValue("kind", securityEvent.Kind);
        command.Parameters.AddWithValue("outcome", (object?)securityEvent.Outcome ?? DBNull.Value);
        command.Parameters.Add(new NpgsqlParameter("user", NpgsqlDbType.Uuid) { Value = (object?)securityEvent.UserId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("tenant", NpgsqlDbType.Uuid) { Value = (object?)securityEvent.TenantId ?? DBNull.Value });
        command.Parameters.AddWithValue("ip", (object?)request?.Connection.RemoteIpAddress?.ToString() ?? DBNull.Value);
        command.Parameters.AddWithValue("agent", (object?)Truncate(request?.Request.Headers.UserAgent.ToString(), 512) ?? DBNull.Value);
        command.Parameters.AddWithValue("correlation", (object?)Truncate(correlation.CorrelationId, 64) ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string? Truncate(string? value, int length) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= length ? value : value[..length];
}
