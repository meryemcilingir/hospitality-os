using HospitalityOS.BuildingBlocks.Time;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>A message that exhausted its attempts (rule E3), for the platform's "Failed events" screen.</summary>
public sealed record FailedOutboxMessage(
    Guid Id,
    string Module,
    string Type,
    Guid TenantId,
    Guid? PropertyId,
    DateTimeOffset OccurredAt,
    int Attempts,
    string? LastError);

/// <summary>Messages of every module's outbox that are still to be delivered (pending or being processed) and that failed.</summary>
public sealed record OutboxBacklog(int Undelivered, int Failed);

public enum OutboxReplayResult
{
    Replayed,
    NotFound,
    NotFailed,
}

/// <summary>
/// Cross-tenant administration of failed messages for platform administrators (<c>platform.outbox.manage</c>), as
/// <c>hos_platform</c>. Not a dispatched command: there is no tenant unit of work for platform-wide operations.
/// </summary>
public interface IOutboxAdministration
{
    Task<IReadOnlyList<FailedOutboxMessage>> ListFailedAsync(int limit, CancellationToken cancellationToken);

    /// <summary>A <c>Failed</c> message becomes <c>Pending</c> again with a fresh attempt budget; consumers that already
    /// handled it are skipped by their inbox.</summary>
    Task<OutboxReplayResult> ReplayAsync(Guid messageId, CancellationToken cancellationToken);

    /// <summary>
    /// How many messages are not delivered yet and how many failed, over every module's outbox. A process that drives
    /// commands one after another (the demo seed, the simulator of task 3.11) waits for 0 undelivered before the next step.
    /// </summary>
    Task<OutboxBacklog> GetBacklogAsync(CancellationToken cancellationToken);
}

internal sealed class OutboxAdministration(PlatformDataSource platform, MessagingRegistry registry, IClock clock) : IOutboxAdministration
{
    public async Task<IReadOnlyList<FailedOutboxMessage>> ListFailedAsync(int limit, CancellationToken cancellationToken)
    {
        var messages = new List<FailedOutboxMessage>();
        await using var connection = await platform.DataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        foreach (var schema in registry.OutboxSchemas)
        {
#pragma warning disable CA2100 // Quoted schema of a registered module; values are parameters.
            await using var command = new NpgsqlCommand(
                $"""
                SELECT id, type, tenant_id, property_id, occurred_at, attempts, last_error
                FROM {MessagingSql.Quote(schema)}.outbox_messages WHERE status = 'Failed' ORDER BY sequence LIMIT @limit
                """,
                connection);
#pragma warning restore CA2100
            command.Parameters.AddWithValue("limit", limit);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                messages.Add(new FailedOutboxMessage(
                    reader.GetGuid(0),
                    schema,
                    reader.GetString(1),
                    reader.GetGuid(2),
                    reader.IsDBNull(3) ? null : reader.GetGuid(3),
                    reader.GetFieldValue<DateTimeOffset>(4),
                    reader.GetInt32(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6)));
            }
        }

        return [.. messages.OrderBy(message => message.OccurredAt).Take(limit)];
    }

    public async Task<OutboxBacklog> GetBacklogAsync(CancellationToken cancellationToken)
    {
        var undelivered = 0;
        var failed = 0;
        await using var connection = await platform.DataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        foreach (var schema in registry.OutboxSchemas)
        {
#pragma warning disable CA2100 // Quoted schema of a registered module.
            await using var command = new NpgsqlCommand(
                $"""
                SELECT count(*) FILTER (WHERE status IN ('Pending', 'Processing'))::int, count(*) FILTER (WHERE status = 'Failed')::int
                FROM {MessagingSql.Quote(schema)}.outbox_messages WHERE status IN ('Pending', 'Processing', 'Failed')
                """,
                connection);
#pragma warning restore CA2100
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            undelivered += reader.GetInt32(0);
            failed += reader.GetInt32(1);
        }

        return new OutboxBacklog(undelivered, failed);
    }

    public async Task<OutboxReplayResult> ReplayAsync(Guid messageId, CancellationToken cancellationToken)
    {
        await using var connection = await platform.DataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        foreach (var schema in registry.OutboxSchemas)
        {
#pragma warning disable CA2100 // Quoted schema of a registered module; values are parameters.
            await using var command = new NpgsqlCommand(
                $"""
                WITH target AS (SELECT id, status FROM {MessagingSql.Quote(schema)}.outbox_messages WHERE id = @id FOR UPDATE),
                     replayed AS (
                         UPDATE {MessagingSql.Quote(schema)}.outbox_messages AS message
                         SET status = 'Pending', attempts = 0, next_attempt_at = @now, locked_until = NULL
                         FROM target WHERE message.id = target.id AND target.status = 'Failed'
                         RETURNING message.id)
                SELECT (SELECT status FROM target), EXISTS (SELECT 1 FROM replayed);
                SELECT pg_notify('{MessagingSql.NotificationChannel}', @schema);
                """,
                connection);
#pragma warning restore CA2100
            command.Parameters.AddWithValue("id", messageId);
            command.Parameters.AddWithValue("now", clock.UtcNow);
            command.Parameters.AddWithValue("schema", schema);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            if (reader.IsDBNull(0))
            {
                continue;
            }

            return reader.GetBoolean(1) ? OutboxReplayResult.Replayed : OutboxReplayResult.NotFailed;
        }

        return OutboxReplayResult.NotFound;
    }
}
