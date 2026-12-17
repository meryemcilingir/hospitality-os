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
        "MigrateOnStartup", "OpenApi__", "Seed__", "env_file",
    ];

    private static readonly string[] _secretMarkers = ["PASSWORD", "KEY", "SECRET", "TOKEN"];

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

    private static Regex KeyPattern(string key) => new($@"^\s*{Regex.Escape(key)}\s*:", RegexOptions.CultureInvariant);

    [GeneratedRegex(@"\$\{[^}]+\}", RegexOptions.CultureInvariant)]
    private static partial Regex InterpolationPattern();

    [GeneratedRegex("Password=[^;]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex PasswordLiteralPattern();

    private sealed record ComposeService(string Name, string? Image, IReadOnlyDictionary<string, string> Environment);

    /// <summary>The parts of the compose file the rules look at: non-comment lines and, per service, image and environment.</summary>
    private sealed class ComposeFile
    {
        public const string RelativePath = "deploy/compose.production.yml";

        private ComposeFile(IReadOnlyList<string> lines, IReadOnlyDictionary<string, ComposeService> services)
        {
            Lines = lines;
            Services = services;
        }

        public IReadOnlyList<string> Lines { get; }

        public IReadOnlyDictionary<string, ComposeService> Services { get; }

        public static ComposeFile Load()
        {
            var path = Path.Combine(RepositoryRoot(), "deploy", "compose.production.yml");
            var lines = File.ReadAllLines(path)
                .Select(StripComment)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();
            return new ComposeFile(lines, ParseServices(lines));
        }

        private static Dictionary<string, ComposeService> ParseServices(List<string> lines)
        {
            var services = new Dictionary<string, ComposeService>(StringComparer.Ordinal);
            var start = lines.FindIndex(line => line == "services:");
            Assert.True(start >= 0, $"{RelativePath} has no services section.");

            string? name = null;
            string? image = null;
            Dictionary<string, string> environment = new(StringComparer.Ordinal);
            string? section = null;
            string? lastKey = null;

            void Flush()
            {
                if (name is not null)
                {
                    services[name] = new ComposeService(name, image, environment);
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
                    section = null;
                    continue;
                }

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

        private static string RepositoryRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "deploy")) && Directory.Exists(Path.Combine(directory.FullName, "backend")))
                {
                    return directory.FullName;
                }
            }

            throw new InvalidOperationException("Repository root (deploy/ and backend/) not found above the test output folder.");
        }
    }
}
