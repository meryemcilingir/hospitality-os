using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.Simulation;

namespace HospitalityOS.Api.Hosting;

/// <summary>
/// The API's one-shot <c>migrate</c> process mode (<c>dotnet HospitalityOS.Api.dll migrate</c>, or <c>Host:Mode=Migrate</c>):
/// applies every pending migration as <c>hos_migrator</c> and exits — 0 when the database is up to date, non-zero on any
/// error, so a deployment can start the API only after it succeeded (compose <c>service_completed_successfully</c>,
/// docs/05-delivery/deployment.md). Running it again is a no-op. The serving API never migrates outside Development and
/// tests and never receives the migrator credential (roadmap note for 2.15, ADR-0012).
/// </summary>
internal static partial class MigrateMode
{
    public const string Verb = "migrate";
    public const string Migrate = SeedDemoMode.Migrate;

    // The composition root insists on the application and platform connection strings while it registers services. The
    // migrate process never starts the host, so it never opens them; a placeholder keeps their credentials out of the
    // migrator's environment, and any accidental use would fail instead of connecting with the wrong role.
    private const string NotUsedConnectionString = "Host=not-used-by-the-migrate-process";

    /// <summary>Turns the <c>migrate</c> verb into the configuration value <c>Host:Mode=Migrate</c>.</summary>
    public static string[] NormalizeArguments(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return [.. args.Select(argument => string.Equals(argument, Verb, StringComparison.OrdinalIgnoreCase) ? $"--{SeedDemoMode.ModeKey}={Migrate}" : argument)];
    }

    /// <summary>
    /// <see langword="true"/> when this process is the migrate mode. Call before any service registration. Throws when
    /// the migration connection string (role <c>hos_migrator</c>) is missing.
    /// </summary>
    public static bool Configure(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (!string.Equals(builder.Configuration[SeedDemoMode.ModeKey], Migrate, StringComparison.Ordinal))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(ConnectionStringNames.Migrations)))
        {
            throw new InvalidOperationException(
                $"The {Verb} mode needs connection string '{ConnectionStringNames.Migrations}' (role hos_migrator).");
        }

        var placeholders = new Dictionary<string, string?> { [DatabaseMigrator.MigrateOnStartupKey] = "false" };
        foreach (var name in new[] { ConnectionStringNames.Database, ConnectionStringNames.Platform })
        {
            if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(name)))
            {
                placeholders[$"ConnectionStrings:{name}"] = NotUsedConnectionString;
            }
        }

        builder.Configuration.AddInMemoryCollection(placeholders);
        return true;
    }

    /// <summary>Applies the pending migrations without starting the host. Returns the process exit code.</summary>
    public static async Task<int> RunAsync(WebApplication app, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);
        await app.MigrateDatabaseAsync(cancellationToken).ConfigureAwait(false);
        return 0;
    }
}
