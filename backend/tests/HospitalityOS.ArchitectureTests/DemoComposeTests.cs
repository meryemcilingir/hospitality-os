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
    private const string SnapshotFile = "demo-templates.json.gz";

    private static readonly string[] _seederEnvironment =
        ["ASPNETCORE_ENVIRONMENT", "ConnectionStrings__Database", "ConnectionStrings__Platform", "DemoTemplates__SnapshotPath"];

    /// <summary>Settings the demo override must not touch, case-insensitive (comments excluded).</summary>
    private static readonly string[] _forbiddenText =
    [
        "seed-demo", "SeedDemo", "Host__Mode", "Host:Mode", "VirtualClock", "Development", "MigrateOnStartup", "OpenApi__",
        "Demo__", "Demo:", "RateLimiting__", "RateLimiting:", "build:", "env_file", "WriteXorExecute", "hos_migrator",
        "HOS_MIGRATOR_PASSWORD", "Auth__",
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
    public void Demo_templates_are_loaded_once_after_the_migrator_and_before_the_api()
    {
        var demo = ProductionComposeTests.ComposeFile.Load(FileName);

        Assert.True(demo.Services.TryGetValue("template-seeder", out var seeder), $"{demo.Path} must have the template-seeder service.");
        Assert.StartsWith("ghcr.io/meryemcilingir/hos-api:", seeder!.Image, StringComparison.Ordinal);
        Assert.Contains("command: [\"seed-templates\"]", seeder.Lines);
        Assert.Contains("restart: \"no\"", seeder.Lines);
        Assert.Equal(_seederEnvironment, seeder.Environment.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Demo", seeder.Environment["ASPNETCORE_ENVIRONMENT"]);
        Assert.Contains("Username=hos_app;", seeder.Environment["ConnectionStrings__Database"], StringComparison.Ordinal);
        Assert.Contains("Username=hos_platform;", seeder.Environment["ConnectionStrings__Platform"], StringComparison.Ordinal);

        // The snapshot reaches the container only through this read-only mount.
        Assert.Contains($"- ./demo/{SnapshotFile}:/demo/{SnapshotFile}:ro", seeder.Lines);
        Assert.Equal($"/demo/{SnapshotFile}", seeder.Environment["DemoTemplates__SnapshotPath"]);

        AssertDependsOn(seeder, "migrator");
        AssertDependsOn(demo.Services["api"], "template-seeder");
        Assert.All(demo.Services.Values, service => Assert.True(service.Image is null || service.Image.StartsWith("ghcr.io/meryemcilingir/hos-", StringComparison.Ordinal)));
    }

    /// <summary>
    /// The production images never contain the demo templates: the snapshot lives in deploy/demo/, outside the images'
    /// build contexts (backend/, frontend/), and no Dockerfile refers to it. The Images workflow also searches the built
    /// API image for it.
    /// </summary>
    [Fact]
    public void Demo_template_snapshot_is_outside_every_image()
    {
        var root = ProductionComposeTests.ComposeFile.RepositoryRoot();
        foreach (var context in new[] { "backend", "frontend" })
        {
            Assert.DoesNotContain(
                Directory.EnumerateFiles(Path.Combine(root, context), "demo-templates*", SearchOption.AllDirectories),
                path => !path.Contains($"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
        }

        foreach (var dockerfile in Directory.EnumerateFiles(Path.Combine(root, "deploy"), "*.Dockerfile"))
        {
            Assert.DoesNotContain("demo-templates", File.ReadAllText(dockerfile), StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void AssertDependsOn(ProductionComposeTests.ComposeService service, string dependency)
    {
        var index = service.Lines.ToList().FindIndex(line => line == $"{dependency}:");
        Assert.True(
            index >= 0 && index + 1 < service.Lines.Count && service.Lines[index + 1] == "condition: service_completed_successfully",
            $"{service.Name} must depend on {dependency} with condition: service_completed_successfully.");
    }

    [Fact]
    public void Production_file_never_runs_the_demo_environment()
    {
        var production = ProductionComposeTests.ComposeFile.Load();

        Assert.DoesNotContain(production.Services.Values, service =>
            service.Environment.TryGetValue("ASPNETCORE_ENVIRONMENT", out var environment) && environment != "Production");
    }
}
