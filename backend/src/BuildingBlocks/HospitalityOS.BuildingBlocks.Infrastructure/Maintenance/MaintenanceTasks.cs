using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Time;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Maintenance;

/// <summary>What one maintenance run did. <see cref="FailedAuditMonths"/> lists months whose partition could not be created.</summary>
public sealed record MaintenanceReport(
    IReadOnlyList<DateOnly> EnsuredAuditMonths,
    IReadOnlyList<DateOnly> FailedAuditMonths,
    long ExpiredIdempotencyRecordsDeleted,
    long ProcessedOutboxMessagesDeleted);

/// <summary>
/// The scheduled maintenance of task 0.11b, as the platform role <c>hos_platform</c> (ADR-0014): audit partitions for
/// the current and the next <see cref="MaintenanceOptions.AuditMonthsAhead"/> months (through the migration-owned
/// <c>SECURITY DEFINER</c> function, no DDL rights of its own), deletion of expired idempotency records (E5: 24 h) and
/// of outbox rows processed longer than the retention ago. Every step is idempotent and independent: one failing step
/// (e.g. a month that already has rows in the default partition) does not stop the others.
/// </summary>
public sealed partial class MaintenanceTasks
{
    private readonly PlatformDataSource _platform;
    private readonly MessagingRegistry _registry;
    private readonly IOptions<MaintenanceOptions> _options;
    private readonly IClock _clock;
    private readonly ILogger<MaintenanceTasks> _logger;

    internal MaintenanceTasks(
        PlatformDataSource platform,
        MessagingRegistry registry,
        IOptions<MaintenanceOptions> options,
        IClock clock,
        ILogger<MaintenanceTasks> logger)
    {
        _platform = platform;
        _registry = registry;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public async Task<MaintenanceReport> RunAsync(CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var (ensured, failed) = await EnsureAuditPartitionsAsync(now, cancellationToken).ConfigureAwait(false);
        var idempotency = await DeleteExpiredIdempotencyRecordsAsync(now, cancellationToken).ConfigureAwait(false);
        var outbox = await DeleteProcessedOutboxMessagesAsync(now, cancellationToken).ConfigureAwait(false);

        var report = new MaintenanceReport(ensured, failed, idempotency, outbox);
        LogRun(_logger, ensured.Count, failed.Count, idempotency, outbox);
        return report;
    }

    private async Task<(List<DateOnly> Ensured, List<DateOnly> Failed)> EnsureAuditPartitionsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ensured = new List<DateOnly>();
        var failed = new List<DateOnly>();
        var first = new DateOnly(now.UtcDateTime.Year, now.UtcDateTime.Month, 1);
        for (var offset = 0; offset <= _options.Value.AuditMonthsAhead; offset++)
        {
            var month = first.AddMonths(offset);
            try
            {
                await using var connection = await _platform.DataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
                await using var command = new NpgsqlCommand("SELECT audit.create_monthly_partition(@month)", connection);
                command.Parameters.AddWithValue("month", month);
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                ensured.Add(month);
            }
            catch (PostgresException exception)
            {
                // Typically 23514: the default partition already holds rows of that month (no partition existed in time).
                LogPartitionFailed(_logger, exception, month);
                failed.Add(month);
            }
        }

        return (ensured, failed);
    }

    private async Task<long> DeleteExpiredIdempotencyRecordsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await _platform.DataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand("DELETE FROM idempotency.idempotency_records WHERE expires_at <= @now", connection);
        command.Parameters.AddWithValue("now", now);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<long> DeleteProcessedOutboxMessagesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        long deleted = 0;
        var cutoff = now - _options.Value.ProcessedOutboxRetention;
        await using var connection = await _platform.DataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        foreach (var schema in _registry.OutboxSchemas)
        {
#pragma warning disable CA2100 // Quoted schema of a registered module; values are parameters.
            await using var command = new NpgsqlCommand(
                $"DELETE FROM {MessagingSql.Quote(schema)}.outbox_messages WHERE status = 'Processed' AND processed_at < @cutoff",
                connection);
#pragma warning restore CA2100
            command.Parameters.AddWithValue("cutoff", cutoff);
            deleted += await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Maintenance: {Ensured} audit partitions ensured, {Failed} failed, {Idempotency} idempotency records and {Outbox} outbox messages deleted")]
    private static partial void LogRun(ILogger logger, int ensured, int failed, long idempotency, long outbox);

    [LoggerMessage(Level = LogLevel.Error, Message = "Audit partition for {Month} could not be created; its rows stay in the default partition")]
    private static partial void LogPartitionFailed(ILogger logger, Exception exception, DateOnly month);
}
