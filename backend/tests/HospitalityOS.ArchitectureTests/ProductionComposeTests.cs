using System.Text.RegularExpressions;

namespace HospitalityOS.ArchitectureTests;

/// <summary>
/// <c>deploy/compose.production.yml</c> runs the published images on the hosting server. It must never turn on what
/// exists only for local development and the demo seed: the virtual clock (<c>seed-demo</c> process mode), the demo
/// endpoints (<c>Demo:Enabled</c>, rule T6), startup migrations or the OpenAPI document; it builds nothing and takes
/// every secret from <c>.env</c>. The file is read as text with a small indentation-based reader (no YAML library in
/// the stack); the rules are deliberately strict so that a new service or variable has to be looked at here.
/// </summary>
public sealed partial class ProductionComposeTests
{
    private const string ImageRegistry = "ghcr.io/meryemcilingir/hos-";

    /// <summary>Text that has no place in the production file at all (comments excluded), case-insensitive.</summary>
    private static readonly string[] _forbiddenText =
    [
        "seed-demo", "SeedDemo", "Host__Mode", "Host:Mode", "Demo__", "Demo:Enabled", "VirtualClock", "Development",
        "MigrateOnStartup", "OpenApi__", "Seed__", "env_file", "WriteXorExecute",
    ];

    private static readonly string[] _secretMarkers = ["PASSWORD", "KEY", "SECRET", "TOKEN"];

    /// <summary>The only variables of the migrator: no application, platform or signing secret.</summary>
    private static readonly string[] _migratorEnvironment = ["ASPNETCORE_ENVIRONMENT", "ConnectionStrings__Migrations"];

    [Fact]
    public void Production_compose_builds_nothing_and_runs_only_published_images()
    {
        var compose = ComposeFile.Load();

        Assert.DoesNotContain(compose.Lines, line => KeyPattern("build").IsMatch(line));
        foreach (var service in compose.Services.Values)
        {
            Assert.False(service.Image is null, $"Service '{service.Name}' has no image.");
            Assert.True(
                service.Image!.StartsWith(ImageRegistry, StringComparison.Ordinal) || service.Image.StartsWith("postgres:", StringComparison.Ordinal),
                $"Service '{service.Name}' runs '{service.Image}', not a published {ImageRegistry}* image.");
        }

        Assert.Contains("api", compose.Services.Keys);
        Assert.Contains("web", compose.Services.Keys);
    }

    [Fact]
    public void Production_compose_never_enables_the_demo_the_virtual_clock_or_development_settings()
    {
        var compose = ComposeFile.Load();

        foreach (var forbidden in _forbiddenText)
        {
            var offending = compose.Lines.Where(line => line.Contains(forbidden, StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.True(offending.Count == 0, $"'{forbidden}' must not appear in {ComposeFile.RelativePath}: {string.Join(" | ", offending)}");
        }

        foreach (var service in compose.Services.Values.Where(service => service.Image?.StartsWith(ImageRegistry + "api", StringComparison.Ordinal) == true))
        {
            Assert.True(
                service.Environment.TryGetValue("ASPNETCORE_ENVIRONMENT", out var environment) && environment == "Production",
                $"Service '{service.Name}' must set ASPNETCORE_ENVIRONMENT: Production explicitly.");
        }
    }

    /// <summary>
    /// The arm64 smoke test runs under QEMU and needs emulation-only settings (W^X off, a long health-check start period).
    /// They live in the workflow's own override file; the server is a native ARM64 host, so neither the production
    /// compose file nor an image may carry them.
    /// </summary>
    [Fact]
    public void Emulation_settings_of_the_smoke_test_stay_out_of_the_production_file_and_the_images()
    {
        var compose = ComposeFile.Load();
        foreach (var service in compose.Services.Values.Where(service => service.Image?.StartsWith(ImageRegistry, StringComparison.Ordinal) == true))
        {
            Assert.DoesNotContain(service.Environment.Keys, key => key.StartsWith("DOTNET_", StringComparison.Ordinal));
            if (service.Name != "migrator")
            {
                Assert.DoesNotContain("healthcheck:", service.Lines);
            }
        }

        foreach (var dockerfile in Directory.EnumerateFiles(Path.Combine(ComposeFile.RepositoryRoot(), "deploy"), "*.Dockerfile"))
        {
            var text = File.ReadAllText(dockerfile);
            Assert.DoesNotContain("WriteXorExecute", text, StringComparison.OrdinalIgnoreCase);
            var startPeriod = StartPeriodPattern().Match(text);
            Assert.True(
                !startPeriod.Success || int.Parse(startPeriod.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) <= 30,
                $"{Path.GetFileName(dockerfile)}: HEALTHCHECK --start-period is sized for a native host (<= 30 s), not for emulation.");
        }
    }

    [Fact]
    public void Production_compose_takes_every_secret_from_the_env_file()
    {
        var compose = ComposeFile.Load();

        foreach (var service in compose.Services.Values)
        {
            foreach (var (key, value) in service.Environment)
            {
                var literal = InterpolationPattern().Replace(value, string.Empty);
                if (_secretMarkers.Any(marker => key.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                {
                    // A secret variable is nothing but ${VARIABLE} from .env.
                    Assert.True(
                        value.Contains("${", StringComparison.Ordinal) && literal.Length == 0,
                        $"{service.Name}.{key} must be ${{VARIABLE}} from .env, not a literal value.");
                }

                // A connection string's password is interpolated: after removing ${...}, "Password=" is empty.
                Assert.False(
                    PasswordLiteralPattern().IsMatch(literal),
                    $"{service.Name}.{key} contains a literal password; use Password=${{VARIABLE}} from .env.");
            }
        }
    }

    [Fact]
    public void Production_compose_migrates_in_a_one_shot_step_before_the_api_starts()
    {
        var compose = ComposeFile.Load();

        Assert.True(compose.Services.TryGetValue("migrator", out var migrator), "The migrator service is missing.");
        Assert.Contains("command: [\"migrate\"]", migrator!.Lines);
        Assert.Contains("restart: \"no\"", migrator.Lines);
        Assert.Equal(_migratorEnvironment, migrator.Environment.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("Username=hos_migrator", migrator.Environment["ConnectionStrings__Migrations"], StringComparison.Ordinal);

        // The API waits for a successful migration (exit 0) and never receives the migrator credential.
        var api = compose.Services["api"];
        var dependsOnMigrator = api.Lines.ToList().FindIndex(line => line == "migrator:");
        Assert.True(
            dependsOnMigrator >= 0 && api.Lines[dependsOnMigrator + 1] == "condition: service_completed_successfully",
            "The api service must depend on migrator with condition: service_completed_successfully.");

        foreach (var service in compose.Services.Values.Where(service => service.Name is not "migrator" and not "postgres"))
        {
            Assert.DoesNotContain(service.Environment.Values, value => value.Contains("hos_migrator", StringComparison.OrdinalIgnoreCase)
                || value.Contains("HOS_MIGRATOR_PASSWORD", StringComparison.Ordinal));
        }
    }

    private static Regex KeyPattern(string key) => new($@"^\s*{Regex.Escape(key)}\s*:", RegexOptions.CultureInvariant);

    [GeneratedRegex(@"\$\{[^}]+\}", RegexOptions.CultureInvariant)]
    private static partial Regex InterpolationPattern();

    [GeneratedRegex(@"--start-period=(\d+)s", RegexOptions.CultureInvariant)]
    private static partial Regex StartPeriodPattern();

    [GeneratedRegex("Password=[^;]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex PasswordLiteralPattern();

    internal sealed record ComposeService(string Name, string? Image, IReadOnlyDictionary<string, string> Environment, IReadOnlyList<string> Lines);

    /// <summary>The parts of the compose file the rules look at: non-comment lines and, per service, image and environment.</summary>
    internal sealed class ComposeFile
    {
        public const string RelativePath = "deploy/compose.production.yml";

        private ComposeFile(string relativePath, IReadOnlyList<string> lines, IReadOnlyDictionary<string, ComposeService> services)
        {
            Path = relativePath;
            Lines = lines;
            Services = services;
        }

        public string Path { get; }

        public IReadOnlyList<string> Lines { get; }

        public IReadOnlyDictionary<string, ComposeService> Services { get; }

        public static ComposeFile Load(string fileName = "compose.production.yml")
        {
            var path = System.IO.Path.Combine(RepositoryRoot(), "deploy", fileName);
            var lines = File.ReadAllLines(path)
                .Select(StripComment)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();
            return new ComposeFile($"deploy/{fileName}", lines, ParseServices(lines));
        }

        private static Dictionary<string, ComposeService> ParseServices(List<string> lines)
        {
            var services = new Dictionary<string, ComposeService>(StringComparer.Ordinal);
            var start = lines.FindIndex(line => line == "services:");
            Assert.True(start >= 0, $"{RelativePath} has no services section.");

            string? name = null;
            string? image = null;
            Dictionary<string, string> environment = new(StringComparer.Ordinal);
            List<string> serviceLines = [];
            string? section = null;
            string? lastKey = null;

            void Flush()
            {
                if (name is not null)
                {
                    services[name] = new ComposeService(name, image, environment, serviceLines);
                }
            }

            foreach (var line in lines.Skip(start + 1))
            {
                var indent = line.Length - line.TrimStart().Length;
                var text = line.Trim();
                if (indent == 0)
                {
                    break;
                }

                if (indent == 2)
                {
                    Flush();
                    name = text.TrimEnd(':');
                    image = null;
                    environment = new Dictionary<string, string>(StringComparer.Ordinal);
                    serviceLines = [];
                    section = null;
                    continue;
                }

                serviceLines.Add(text);

                if (indent == 4)
                {
                    var (key, value) = Split(text);
                    section = key;
                    if (key == "image")
                    {
                        image = value;
                    }

                    continue;
                }

                if (section != "environment")
                {
                    continue;
                }

                if (indent == 6)
                {
                    var (key, value) = Split(text);
                    lastKey = key;
                    environment[key] = value.Trim('"', '>', '-', ' ');
                }
                else if (lastKey is not null)
                {
                    // Folded value (>-) continues on deeper-indented lines.
                    environment[lastKey] = (environment[lastKey] + " " + text).Trim();
                }
            }

            Flush();
            return services;
        }

        private static (string Key, string Value) Split(string text)
        {
            var colon = text.IndexOf(':', StringComparison.Ordinal);
            return colon < 0 ? (text, string.Empty) : (text[..colon].Trim(), text[(colon + 1)..].Trim());
        }

        private static string StripComment(string line)
        {
            var trimmed = line.TrimStart();
            return trimmed.StartsWith('#') ? string.Empty : line.TrimEnd();
        }

        public static string RepositoryRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            {
                if (Directory.Exists(System.IO.Path.Combine(directory.FullName, "deploy")) && Directory.Exists(System.IO.Path.Combine(directory.FullName, "backend")))
                {
                    return directory.FullName;
                }
            }

            throw new InvalidOperationException("Repository root (deploy/ and backend/) not found above the test output folder.");
        }
    }
}
