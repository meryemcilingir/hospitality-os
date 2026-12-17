using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Applies the migrations of every registered module DbContext with the migration role (ADR-0012): at startup when
/// <c>Database:MigrateOnStartup</c> is true (development, tests), otherwise in the one-shot <c>migrate</c> process
/// that runs before the API (deploy/compose.production.yml, docs/05-delivery/deployment.md). EF Core applies only
/// pending migrations under its migration lock, so running the step again is a no-op.
/// </summary>
public static partial class DatabaseMigrator
{
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    public static async Task MigrateDatabaseIfConfiguredAsync(this IHost host, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(host);

        var configuration = host.Services.GetRequiredService<IConfiguration>();
        if (!configuration.GetValue<bool>(MigrateOnStartupKey))
        {
            return;
        }

        await host.MigrateDatabaseAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Applies every pending migration of every module, as <c>hos_migrator</c>. Returns how many were applied.</summary>
    /// <exception cref="InvalidOperationException">Connection string <see cref="ConnectionStringNames.Migrations"/> is not configured.</exception>
    public static async Task<int> MigrateDatabaseAsync(this IHost host, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(host);

        var configuration = host.Services.GetRequiredService<IConfiguration>();
        var connectionString = configuration.GetConnectionString(ConnectionStringNames.Migrations);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringNames.Migrations}' (role hos_migrator) is not configured; migrations cannot run.");
        }

        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseMigrator).FullName!);
        var total = 0;
        foreach (var registration in host.Services.GetServices<ModuleDbContextRegistration>())
        {
            var applied = await registration.Migrate(host.Services, connectionString, registration.Schema, cancellationToken).ConfigureAwait(false);
            LogMigrated(logger, registration.ContextType.Name, registration.Schema, applied);
            total += applied;
        }

        LogDone(logger, total);
        return total;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrations of {DbContext} (schema {Schema}): {Applied} applied")]
    private static partial void LogMigrated(ILogger logger, string dbContext, string schema, int applied);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database is up to date: {Applied} migrations applied in total")]
    private static partial void LogDone(ILogger logger, int applied);
}
