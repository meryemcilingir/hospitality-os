using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Scheduling;

/// <summary>
/// Runs <see cref="PropertyJobRunner"/> at start and then every <see cref="PropertyJobOptions.Interval"/> (Q9:
/// <c>BackgroundService</c> + <c>PeriodicTimer</c>). A failed run is logged and retried at the next tick.
/// </summary>
internal sealed partial class PropertyJobService(PropertyJobRunner runner, IOptions<PropertyJobOptions> options, ILogger<PropertyJobService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Interval);
        do
        {
            try
            {
                await runner.RunAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogRunFailed(logger, exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Scheduled property jobs failed; retrying at the next interval")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);
}
