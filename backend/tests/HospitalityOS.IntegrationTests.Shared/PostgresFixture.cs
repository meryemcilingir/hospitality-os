using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace HospitalityOS.IntegrationTests;

/// <summary>
/// One PostgreSQL container per test run (docs/01-architecture/observability-and-testing.md §3), initialised by the
/// production role script, migrated once through the real startup path (<c>Database:MigrateOnStartup</c> with
/// <c>hos_migrator</c>), and shared by every test class of the assembly. Tests isolate their data by creating their own
/// tenants with fresh ids, so they can run in parallel against one database.
/// </summary>
/// <remarks>Register per test assembly: <c>[assembly: AssemblyFixture(typeof(PostgresFixture))]</c>.</remarks>
public sealed class PostgresFixture : IAsyncLifetime
{
    /// <summary>Same image as docker-compose.yml.</summary>
    public const string Image = "postgres:18-alpine";

    private const string DatabaseName = "hospitality_os";
    private const string InitScript = "Database/01-roles.sh";

    // Fresh per run; the container is private to the run and removed afterwards.
    private readonly string _migratorPassword = Guid.NewGuid().ToString("N");
    private readonly string _appPassword = Guid.NewGuid().ToString("N");
    private readonly string _platformPassword = Guid.NewGuid().ToString("N");
    private readonly PostgreSqlContainer _container;
    private ApiFactory? _api;

    public PostgresFixture()
    {
        var script = Path.Combine(AppContext.BaseDirectory, InitScript);
        if (!File.Exists(script))
        {
            throw new FileNotFoundException("The role init script was not copied to the test output.", script);
        }

        _container = new PostgreSqlBuilder(Image)
            .WithDatabase(DatabaseName)
            .WithUsername("bootstrap")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .WithEnvironment("HOS_MIGRATOR_PASSWORD", _migratorPassword)
            .WithEnvironment("HOS_APP_PASSWORD", _appPassword)
            .WithEnvironment("HOS_PLATFORM_PASSWORD", _platformPassword)
            .WithResourceMapping(FilePath.Of(script), DirectoryPath.Of("/docker-entrypoint-initdb.d/"))
            .Build();
    }

    /// <summary>The bootstrap superuser. Bypasses RLS: only for tests that must look past both isolation layers.</summary>
    public string SuperuserConnectionString => _container.GetConnectionString();

    /// <summary>Owner role <c>hos_migrator</c> (subject to RLS because every policy is forced).</summary>
    public string MigratorConnectionString => ConnectionStringFor(DatabaseRoles.Migrator, _migratorPassword);

    /// <summary>Application role <c>hos_app</c>, the role the API uses.</summary>
    public string AppConnectionString => ConnectionStringFor(DatabaseRoles.App, _appPassword);

    /// <summary>Platform role <c>hos_platform</c> (BYPASSRLS; rights only on the outbox tables).</summary>
    public string PlatformConnectionString => ConnectionStringFor(DatabaseRoles.Platform, _platformPassword);

    /// <summary>The shared in-process API, already started and migrated.</summary>
    public ApiFactory Api => _api ?? throw new InvalidOperationException("The fixture is not initialised.");

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        await WaitForRolesAsync();

        _api = new ApiFactory(this, migrateOnStartup: true);
        await _api.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_api is not null)
        {
            await _api.DisposeAsync();
        }

        await _container.DisposeAsync();
    }

    /// <summary>An application-role connection string with extra settings (e.g. a pool of one connection).</summary>
    public string AppConnectionStringWith(Action<NpgsqlConnectionStringBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new NpgsqlConnectionStringBuilder(AppConnectionString);
        configure(builder);
        return builder.ConnectionString;
    }

    private string ConnectionStringFor(string role, string password) =>
        new NpgsqlConnectionStringBuilder(SuperuserConnectionString) { Username = role, Password = password }.ConnectionString;

    // The image runs init scripts on a temporary socket-only server before it accepts TCP; this makes the dependency
    // on the script explicit instead of relying on the container wait strategy.
    private async Task WaitForRolesAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (true)
        {
            try
            {
                await using var connection = new NpgsqlConnection(AppConnectionString);
                await connection.OpenAsync(timeout.Token);
                return;
            }
            catch (NpgsqlException) when (!timeout.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), timeout.Token);
            }
        }
    }
}
