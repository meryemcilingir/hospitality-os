using HospitalityOS.Modules.Platform.Contracts;
using HospitalityOS.Simulation;

namespace HospitalityOS.Api.Hosting;

/// <summary>
/// The API's one-shot <c>seed-templates</c> process mode (<c>dotnet HospitalityOS.Api.dll seed-templates</c>, or
/// <c>Host:Mode=SeedTemplates</c>) for the hosted demo (task 2.15): loads the frozen Aurora and Harbor City Hotel
/// templates from the snapshot file (<c>DemoTemplates:SnapshotPath</c>, mounted by deploy/compose.demo.yml — never part of
/// an image) into the database and exits; runs after <c>migrate</c> and before the API. Templates that exist are left
/// alone, so a second run is a no-op. No virtual clock and no simulated staff: the rows are loaded as they were frozen,
/// and every sandbox moves their dates to its own today (ADR-0018). Runs only in the <c>Demo</c> environment; anywhere
/// else the process does not start.
/// </summary>
internal static partial class SeedTemplatesMode
{
    public const string Verb = "seed-templates";
    public const string SeedTemplates = SeedDemoMode.SeedTemplates;
    public const string SnapshotPathKey = "DemoTemplates:SnapshotPath";

    /// <summary>Turns the <c>seed-templates</c> verb into the configuration value <c>Host:Mode=SeedTemplates</c>.</summary>
    public static string[] NormalizeArguments(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return [.. args.Select(argument => string.Equals(argument, Verb, StringComparison.OrdinalIgnoreCase) ? $"--{SeedDemoMode.ModeKey}={SeedTemplates}" : argument)];
    }

    /// <summary>
    /// <see langword="true"/> when this process is the seed-templates mode. Throws — the process does not start — outside
    /// the Demo environment or without a snapshot file.
    /// </summary>
    public static bool Configure(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (!string.Equals(builder.Configuration[SeedDemoMode.ModeKey], SeedTemplates, StringComparison.Ordinal))
        {
            return false;
        }

        if (!DemoEnvironment.IsDemo(builder.Environment))
        {
            throw new InvalidOperationException(
                $"The {Verb} mode runs only in the {DemoEnvironment.Name} environment; this is '{builder.Environment.EnvironmentName}'. The process does not start.");
        }

        var path = builder.Configuration[SnapshotPathKey];
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new InvalidOperationException($"The {Verb} mode needs the snapshot file in {SnapshotPathKey} (is '{path}').");
        }

        return true;
    }

    /// <summary>Loads the missing templates without starting the host. Returns the process exit code.</summary>
    public static async Task<int> RunAsync(WebApplication app, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedTemplatesMode).FullName!);
        await using var file = File.OpenRead(app.Configuration[SnapshotPathKey]!);
        await using var scope = app.Services.CreateAsyncScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<IDemoTemplates>().ImportAsync(file, cancellationToken).ConfigureAwait(false);
        LogLoaded(logger, loaded.Count, loaded.Count == 0 ? "none" : string.Join(", ", loaded));
        return 0;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo templates are in place: {Count} demo templates loaded ({Keys})")]
    private static partial void LogLoaded(ILogger logger, int count, string keys);
}
