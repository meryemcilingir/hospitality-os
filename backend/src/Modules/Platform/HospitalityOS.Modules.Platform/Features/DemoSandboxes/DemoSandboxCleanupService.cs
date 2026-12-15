using HospitalityOS.Modules.Platform.Infrastructure.Cloning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace HospitalityOS.Modules.Platform.Features.DemoSandboxes;

/// <summary>
/// Deletes expired demo sandboxes every <see cref="DemoOptions.CleanupInterval"/> (ADR-0006), only in demo mode, and
/// reads the clone catalog at start. A failed run is logged and retried at the next tick (deletion is idempotent).
/// </summary>
internal sealed partial class DemoSandboxCleanupService(
    IServiceScopeFactory scopes,
    TenantCloner cloner,
    NpgsqlDataSource app,
    IOptions<DemoOptions> options,
    ILogger<DemoSandboxCleanupService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        try
        {
            await cloner.WarmUpAsync(app, stoppingToken).ConfigureAwait(false);
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DemoTemplates>().RestageOutdatedAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(logger, exception);
        }

        using var timer = new PeriodicTimer(options.Value.CleanupInterval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var deleted = await scope.ServiceProvider.GetRequiredService<DemoSandboxes>().DeleteExpiredAsync(stoppingToken).ConfigureAwait(false);
                if (deleted > 0)
                {
                    LogDeleted(logger, deleted);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogFailed(logger, exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo clean-up deleted {Count} expired sandboxes")]
    private static partial void LogDeleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo clean-up failed; retrying at the next interval")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
