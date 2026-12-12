using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.IntegrationTests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.TenantIsolationTests.Probes;

/// <summary>
/// An API host with the probe handlers and a test-only endpoint <c>GET /_test/session</c> behind the full pipeline
/// (authentication → tenant context → dispatcher → transaction behaviour).
/// </summary>
public static class ProbeApi
{
    public const string SessionRoute = "/_test/session";

    public static ApiFactory Create(PostgresFixture database, string? appConnectionString = null) =>
        new(
            database,
            appConnectionString: appConnectionString,
            configureServices: services =>
            {
                services.AddSingleton<ProbeCalls>();
                services.AddRequestHandlers(typeof(ProbeApi).Assembly);
                services.AddSingleton<IStartupFilter, ProbeEndpoints>();
            });

    private sealed class ProbeEndpoints : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseRouting();
            app.UseEndpoints(endpoints => endpoints.MapGet(
                SessionRoute,
                async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                    (await dispatcher.QueryAsync(new GetSessionSnapshot(), cancellationToken)).ToHttpResult()));
        };
    }
}

/// <summary>Shared probe host per test class.</summary>
public sealed class ProbeApiFixture(PostgresFixture database) : IAsyncLifetime
{
    public ApiFactory Api { get; } = ProbeApi.Create(database);

    public ValueTask InitializeAsync() => new(Api.StartAsync());

    public ValueTask DisposeAsync() => Api.DisposeAsync();
}
