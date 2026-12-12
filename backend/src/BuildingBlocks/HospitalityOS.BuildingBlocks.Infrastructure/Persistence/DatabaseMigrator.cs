using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Applies the migrations of every registered module DbContext with the migration role (ADR-0012). Runs at startup
/// when <c>Database:MigrateOnStartup</c> is true (development, tests); other environments get a dedicated migration
/// step later (docs/01-architecture/data-and-persistence.md §1).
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

        var connectionString = configuration.GetConnectionString(ConnectionStringNames.Migrations);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"{MigrateOnStartupKey} is true but connection string '{ConnectionStringNames.Migrations}' (role hos_migrator) is not configured.");
        }

        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseMigrator).FullName!);
        foreach (var registration in host.Services.GetServices<ModuleDbContextRegistration>())
        {
            LogMigrating(logger, registration.ContextType.Name, registration.Schema);
            await registration.Migrate(host.Services, connectionString, registration.Schema, cancellationToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying migrations of {DbContext} (schema {Schema})")]
    private static partial void LogMigrating(ILogger logger, string dbContext, string schema);
}
