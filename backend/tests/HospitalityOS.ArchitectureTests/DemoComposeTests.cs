namespace HospitalityOS.ArchitectureTests;

/// <summary>
/// <c>deploy/compose.demo.yml</c> turns the production stack into the hosted demo by switching the API's environment to
/// <c>Demo</c>. It may not do more than that: no virtual clock or seed-demo process mode, no Development settings, and no
/// way around the sandbox limits — those come from appsettings.Demo.json in the image and are enforced at start-up
/// (DemoEnvironment, DemoEnvironmentTests). The production file itself never says Demo (ProductionComposeTests).
/// </summary>
public sealed class DemoComposeTests
{
    private const string FileName = "compose.demo.yml";

    /// <summary>Settings the demo override must not touch, case-insensitive (comments excluded).</summary>
    private static readonly string[] _forbiddenText =
    [
        "seed-demo", "SeedDemo", "Host__Mode", "Host:Mode", "VirtualClock", "Development", "MigrateOnStartup", "OpenApi__",
        "Demo__", "Demo:", "RateLimiting__", "RateLimiting:", "build:", "image:", "env_file", "WriteXorExecute",
    ];

    [Fact]
    public void Demo_override_runs_the_api_in_the_demo_environment()
    {
        var demo = ProductionComposeTests.ComposeFile.Load(FileName);

        Assert.True(demo.Services.TryGetValue("api", out var api), $"{demo.Path} must configure the api service.");
        Assert.Equal("Demo", api!.Environment.GetValueOrDefault("ASPNETCORE_ENVIRONMENT"));
    }

    [Fact]
    public void Demo_override_never_enables_the_virtual_clock_and_never_bypasses_the_sandbox_limits()
    {
        var demo = ProductionComposeTests.ComposeFile.Load(FileName);

        foreach (var forbidden in _forbiddenText)
        {
            var offending = demo.Lines.Where(line => line.Contains(forbidden, StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.True(offending.Count == 0, $"'{forbidden}' must not appear in {demo.Path}: {string.Join(" | ", offending)}");
        }
    }

    [Fact]
    public void Production_file_never_runs_the_demo_environment()
    {
        var production = ProductionComposeTests.ComposeFile.Load();

        Assert.DoesNotContain(production.Services.Values, service =>
            service.Environment.TryGetValue("ASPNETCORE_ENVIRONMENT", out var environment) && environment != "Production");
    }
}
