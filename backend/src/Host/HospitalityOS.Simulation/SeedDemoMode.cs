using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.Simulation.DemoTemplate;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace HospitalityOS.Simulation;

/// <summary>
/// The API's separate <c>seed-demo</c> process mode (<c>dotnet HospitalityOS.Api.dll seed-demo</c>, or
/// <c>Host:Mode=SeedDemo</c>): the same application, on a <see cref="VirtualClock"/>, listening on loopback only, loads
/// the base seed (<c>Seed:BaseSqlPath</c>), plays the demo template through its own HTTP endpoints and exits. It is never
/// a mode of a serving API: outside <c>Development</c> the process refuses to start (tested).
/// </summary>
public static partial class SeedDemoMode
{
    public const string Verb = "seed-demo";
    public const string ModeKey = "Host:Mode";
    public const string SeedDemo = "SeedDemo";
    public const string BaseSqlPathKey = "Seed:BaseSqlPath";

    private const char PsqlMetaCommandPrefix = (char)92; // backslash: \set and friends are psql commands, not SQL

    /// <summary>Turns the <c>seed-demo</c> verb into the configuration value <c>Host:Mode=SeedDemo</c>.</summary>
    public static string[] NormalizeArguments(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return [.. args.Select(argument => string.Equals(argument, Verb, StringComparison.OrdinalIgnoreCase) ? $"--{ModeKey}={SeedDemo}" : argument)];
    }

    /// <summary>
    /// <see langword="true"/> when this process is the seed-demo mode; then the virtual clock replaces the system clock and
    /// the server listens on loopback only. Throws — the application does not start — when the mode is asked for outside
    /// the Development environment, or an unknown mode is configured.
    /// </summary>
    public static bool Configure(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var mode = builder.Configuration[ModeKey];
        if (string.IsNullOrEmpty(mode))
        {
            return false;
        }

        if (!string.Equals(mode, SeedDemo, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Unknown {ModeKey} '{mode}'. The only process mode is '{SeedDemo}'.");
        }

        if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"The {Verb} mode (virtual clock) runs only in the Development environment; this is '{builder.Environment.EnvironmentName}'. The application does not start.");
        }

        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddVirtualClock(new VirtualClock());
        return true;
    }

    /// <summary>Loads the base seed, plays the demo template through the API and stops. Returns the process exit code.</summary>
    public static async Task<int> RunAsync(WebApplication app, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedDemoMode));
        if (app.Configuration[BaseSqlPathKey] is { Length: > 0 } path)
        {
            await RunSqlScriptAsync(app.Configuration.GetConnectionString(ConnectionStringNames.Database)!, path, cancellationToken).ConfigureAwait(false);
            LogBaseSeed(logger, path);
        }

        await app.StartAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
            // No cookie jar: every simulated user has its own refresh cookie, kept by SimulationApi.
            using var handler = new HttpClientHandler { UseCookies = false };
            using var http = new HttpClient(handler) { BaseAddress = new Uri(address), Timeout = TimeSpan.FromMinutes(2) };
            var outcome = await PlayAsync(app.Services, http, cancellationToken).ConfigureAwait(false);
            LogOutcome(logger, outcome);
            return 0;
        }
        catch (SimulationStepException exception)
        {
            LogFailed(logger, exception);
            return 1;
        }
        finally
        {
            await app.StopAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Plays the demo template against an API reachable through <paramref name="http"/> (also used by the tests). The
    /// client must not keep cookies: several users act through it, each with its own refresh cookie.
    /// </summary>
    public static Task<DemoSeedOutcome> PlayAsync(IServiceProvider services, HttpClient http, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var clock = services.GetRequiredService<VirtualClock>();
        var loggers = services.GetRequiredService<ILoggerFactory>();
        var api = new SimulationApi(http, clock, "aurora-demo-template");
        var operations = new HotelOperations(api, new OutboxQuiescence(services.GetRequiredService<IOutboxAdministration>()), loggers.CreateLogger<HotelOperations>());
        return new DemoTemplateSeeder(operations, loggers.CreateLogger<DemoTemplateSeeder>()).RunAsync(cancellationToken);
    }

    /// <summary>Runs a psql seed script (meta-commands skipped) as the application role.</summary>
    public static async Task RunSqlScriptAsync(string connectionString, string path, CancellationToken cancellationToken)
    {
        var sql = string.Join('\n', (await File.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false)).Where(line => !line.TrimStart().StartsWith(PsqlMetaCommandPrefix)));
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2100 // The repository's own seed script, configured by the developer.
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 300 };
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Base seed loaded from {Path}")]
    private static partial void LogBaseSeed(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo template seeded: {Outcome}")]
    private static partial void LogOutcome(ILogger logger, DemoSeedOutcome outcome);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo template seed failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
