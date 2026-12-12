using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Maintenance;

/// <summary>
/// Runs <see cref="MaintenanceTasks"/> at start and then every <see cref="MaintenanceOptions.Interval"/> with a
/// <see cref="PeriodicTimer"/> (Q9: <c>BackgroundService</c> + <c>PeriodicTimer</c>). A failed run is logged and retried
/// at the next tick.
/// </summary>
internal sealed partial class MaintenanceService(MaintenanceTasks tasks, IOptions<MaintenanceOptions> options, ILogger<MaintenanceService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Interval);
        do
        {
            try
            {
                await tasks.RunAsync(stoppingToken).ConfigureAwait(false);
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

    [LoggerMessage(Level = LogLevel.Error, Message = "Maintenance run failed; retrying at the next interval")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);
}
