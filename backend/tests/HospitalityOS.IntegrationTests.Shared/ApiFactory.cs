using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.IntegrationTests;

/// <summary>
/// The real API in process (environment <c>Testing</c>), connected as <c>hos_app</c>, with <see cref="TestAuthHandler"/>
/// as the default authentication scheme until JWT exists (task 0.7).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    // Program assigns Serilog's static bootstrap logger; hosts starting in parallel would freeze each other's logger.
    private static readonly SemaphoreSlim _startLock = new(1, 1);

    private readonly PostgresFixture _database;
    private readonly bool _migrateOnStartup;
    private readonly string? _appConnectionString;
    private readonly Action<IServiceCollection>? _configureServices;
    private readonly Action<IWebHostBuilder>? _configureWebHost;

    /// <param name="database">The run's database.</param>
    /// <param name="migrateOnStartup">Only the fixture's shared instance migrates.</param>
    /// <param name="appConnectionString">Overrides the <c>hos_app</c> connection string (e.g. pool size).</param>
    /// <param name="configureServices">Extra test services (handlers, endpoints).</param>
    /// <param name="configureWebHost">Extra host configuration (e.g. a startup filter mapping test endpoints).</param>
    public ApiFactory(
        PostgresFixture database,
        bool migrateOnStartup = false,
        string? appConnectionString = null,
        Action<IServiceCollection>? configureServices = null,
        Action<IWebHostBuilder>? configureWebHost = null)
    {
        _database = database;
        _migrateOnStartup = migrateOnStartup;
        _appConnectionString = appConnectionString;
        _configureServices = configureServices;
        _configureWebHost = configureWebHost;
    }

    /// <summary>Builds and starts the host (runs startup migrations when enabled).</summary>
    public async Task StartAsync()
    {
        await _startLock.WaitAsync();
        try
        {
            _ = Services;
        }
        finally
        {
            _startLock.Release();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        // UseSetting (not ConfigureAppConfiguration): Program reads these while building its services.
        builder.UseSetting($"ConnectionStrings:{ConnectionStringNames.Database}", _appConnectionString ?? _database.AppConnectionString);
        builder.UseSetting($"ConnectionStrings:{ConnectionStringNames.Migrations}", _database.MigratorConnectionString);
        builder.UseSetting(DatabaseMigrator.MigrateOnStartupKey, _migrateOnStartup ? "true" : "false");

        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            _configureServices?.Invoke(services);
        });

        _configureWebHost?.Invoke(builder);
    }
}
