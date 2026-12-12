using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Runs <see cref="OutboxProcessor"/> continuously: after every commit that published an event (<c>LISTEN
/// hos_outbox</c>, sent by the publisher with <c>pg_notify</c>) and at least every <see cref="OutboxOptions.PollInterval"/>
/// (fallback, and for retries that become due). Registered only when <c>Messaging:Outbox:Enabled</c> is true.
/// </summary>
internal sealed partial class OutboxProcessorService(
    OutboxProcessor processor,
    PlatformDataSource platform,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessorService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var listener = await platform.DataSource.OpenConnectionAsync(stoppingToken).ConfigureAwait(false);
                await using (var listen = new NpgsqlCommand($"LISTEN {MessagingSql.NotificationChannel}", listener))
                {
                    await listen.ExecuteNonQueryAsync(stoppingToken).ConfigureAwait(false);
                }

                while (!stoppingToken.IsCancellationRequested)
                {
                    // Drain: a full batch means more may be waiting.
                    while (await processor.ProcessBatchAsync(stoppingToken).ConfigureAwait(false) >= options.Value.BatchSize)
                    {
                    }

                    // Returns on NOTIFY or after the poll interval.
                    await listener.WaitAsync(options.Value.PollInterval, stoppingToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogLoopFailed(logger, exception);
                await Task.Delay(options.Value.PollInterval, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox processor loop failed; restarting after the poll interval")]
    private static partial void LogLoopFailed(ILogger logger, Exception exception);
}
