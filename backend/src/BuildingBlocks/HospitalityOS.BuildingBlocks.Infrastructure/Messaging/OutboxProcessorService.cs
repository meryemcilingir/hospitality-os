using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Runs <see cref="OutboxProcessor"/> continuously with <b>one loop per module outbox</b> (messaging-and-consistency.md
/// §3): a slow consumer or a failing outbox holds back only its own module's events. Each loop drains its outbox after
/// every commit that published to it (<c>LISTEN hos_outbox</c>; the publisher's <c>pg_notify</c> payload is the schema)
/// and at least every <see cref="OutboxOptions.PollInterval"/> (fallback, and for retries that become due). Order within
/// an outbox is kept (one loop, publication order); there is no order across outboxes, as before. Registered only when
/// <c>Messaging:Outbox:Enabled</c> is true.
/// </summary>
internal sealed partial class OutboxProcessorService(
    OutboxProcessor processor,
    PlatformDataSource platform,
    MessagingRegistry registry,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessorService> logger)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // One pending wake-up per outbox is enough: a loop drains everything that is due when it wakes.
        var wakeUps = registry.OutboxSchemas.ToDictionary(
            schema => schema,
            _ => Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite }),
            StringComparer.Ordinal);

        return Task.WhenAll(
            [
                ListenAsync(wakeUps, stoppingToken),
                .. wakeUps.Select(pair => RunOutboxAsync(pair.Key, pair.Value.Reader, stoppingToken)),
            ]);
    }

    /// <summary>One connection listens for every outbox and wakes the loop of the schema named in the notification.</summary>
    private async Task ListenAsync(IReadOnlyDictionary<string, Channel<bool>> wakeUps, CancellationToken stoppingToken)
    {
        void WakeAll()
        {
            foreach (var channel in wakeUps.Values)
            {
                channel.Writer.TryWrite(true);
            }
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var listener = await platform.DataSource.OpenConnectionAsync(stoppingToken).ConfigureAwait(false);
                listener.Notification += (_, notification) =>
                {
                    if (wakeUps.TryGetValue(notification.Payload, out var channel))
                    {
                        channel.Writer.TryWrite(true);
                    }
                    else
                    {
                        WakeAll();
                    }
                };
                await using (var listen = new NpgsqlCommand($"LISTEN {MessagingSql.NotificationChannel}", listener))
                {
                    await listen.ExecuteNonQueryAsync(stoppingToken).ConfigureAwait(false);
                }

                // Notifications sent while no connection listened are lost: catch up once per (re)connect.
                WakeAll();
                while (!stoppingToken.IsCancellationRequested)
                {
                    // Raises Notification; the timeout makes a dead connection surface as an exception.
                    await listener.WaitAsync(options.Value.PollInterval, stoppingToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogListenerFailed(logger, exception);
                if (!await DelayAsync(options.Value.PollInterval, stoppingToken).ConfigureAwait(false))
                {
                    return;
                }
            }
        }
    }

    private async Task RunOutboxAsync(string schema, ChannelReader<bool> wakeUp, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Drain: a full batch means more may be waiting.
                while (await processor.ProcessBatchAsync(schema, stoppingToken).ConfigureAwait(false) >= options.Value.BatchSize)
                {
                }

                // Returns on a notification for this outbox or after the poll interval.
                using var poll = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                poll.CancelAfter(options.Value.PollInterval);
                try
                {
                    await wakeUp.WaitToReadAsync(poll.Token).ConfigureAwait(false);
                    wakeUp.TryRead(out _);
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogOutboxLoopFailed(logger, exception, schema);
                if (!await DelayAsync(options.Value.PollInterval, stoppingToken).ConfigureAwait(false))
                {
                    return;
                }
            }
        }
    }

    /// <returns>False when the service is stopping.</returns>
    private static async Task<bool> DelayAsync(TimeSpan delay, CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox listener failed; reconnecting after the poll interval")]
    private static partial void LogListenerFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox loop of {Schema} failed; it restarts after the poll interval, the other outboxes go on")]
    private static partial void LogOutboxLoopFailed(ILogger logger, Exception exception, string schema);
}
