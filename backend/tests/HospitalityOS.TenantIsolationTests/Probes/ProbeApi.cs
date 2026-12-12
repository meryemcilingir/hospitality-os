using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.IntegrationTests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.TenantIsolationTests.Probes;

/// <summary>
/// An API host with the probe handlers and test-only endpoints behind the full pipeline (authentication → tenant
/// context → authorization → dispatcher → transaction behaviour).
/// </summary>
public static class ProbeApi
{
    public const string SessionRoute = "/_test/session";

    /// <summary>
    /// Simulates a bug: the endpoint itself passes the tenant edge check, then dispatches in a fresh DI scope that has
    /// no tenant context (as a job that forgot to restore it would). Must stay a 500, never a 403.
    /// </summary>
    public const string TenantlessScopeRoute = "/_test/tenantless-scope";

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
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapGet(
                    SessionRoute,
                    async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                        (await dispatcher.QueryAsync(new GetSessionSnapshot(), cancellationToken)).ToHttpResult());
                endpoints.MapGet(
                    TenantlessScopeRoute,
                    async (IServiceScopeFactory scopes, CancellationToken cancellationToken) =>
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
                        return (await dispatcher.QueryAsync(new GetSessionSnapshot(), cancellationToken)).ToHttpResult();
                    });
            });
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
