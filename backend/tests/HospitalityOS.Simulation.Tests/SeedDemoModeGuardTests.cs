using HospitalityOS.IntegrationTests;
using Microsoft.AspNetCore.Hosting;

namespace HospitalityOS.Simulation.Tests;

/// <summary>
/// The virtual clock never reaches a serving API: the seed-demo process mode starts only in Development. In any other
/// environment the application refuses to start (owner, 2026-12-14) — the hosted Demo environment included.
/// </summary>
public sealed class SeedDemoModeGuardTests(SimulationDatabase database)
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Demo")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public async Task Seed_demo_mode_outside_development_does_not_start(string environment)
    {
        await using var api = new ApiFactory(
            database,
            configureWebHost: builder => builder.UseEnvironment(environment),
            settings: new Dictionary<string, string> { [SeedDemoMode.ModeKey] = SeedDemoMode.SeedDemo });

        var exception = await Assert.ThrowsAnyAsync<Exception>(api.StartAsync);

        Assert.Contains("runs only in the Development environment", Flatten(exception), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unknown_process_mode_does_not_start()
    {
        await using var api = new ApiFactory(database, settings: new Dictionary<string, string> { [SeedDemoMode.ModeKey] = "Simulate" });

        var exception = await Assert.ThrowsAnyAsync<Exception>(api.StartAsync);

        Assert.Contains("Unknown Host:Mode", Flatten(exception), StringComparison.Ordinal);
    }

    [Fact]
    public void The_seed_demo_verb_becomes_the_mode_setting()
    {
        Assert.Equal(["--Host:Mode=SeedDemo", "--urls=x"], SeedDemoMode.NormalizeArguments(["seed-demo", "--urls=x"]));
    }

    private static string Flatten(Exception exception)
    {
        var messages = new List<string>();
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return string.Join(" | ", messages);
    }
}
