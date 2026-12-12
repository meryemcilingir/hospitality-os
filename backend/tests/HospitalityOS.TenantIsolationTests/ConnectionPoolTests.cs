using System.Net.Http.Json;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.IntegrationTests;
using HospitalityOS.TenantIsolationTests.Probes;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace HospitalityOS.TenantIsolationTests;

/// <summary>
/// A pooled connection never carries a tenant into the next request (docs/01-architecture/multi-tenancy.md §4,
/// "Why SET LOCAL and not SET").
/// </summary>
/// <remarks>
/// The API here has a pool of exactly one connection, so every request and every raw check reuses the same server
/// session (asserted via <c>pg_backend_pid()</c>). Npgsql's reset on close (<c>DISCARD ALL</c>) is switched off: it would
/// hide a session-level <c>SET</c>, and the test must prove that the transaction-local setting alone is safe — as it
/// has to be behind a transaction-pooling proxy or within one scope that runs several units of work.
/// </remarks>
public sealed class ConnectionPoolTests(PostgresFixture database, ConnectionPoolTests.SingleConnectionApi pooled)
    : IClassFixture<ConnectionPoolTests.SingleConnectionApi>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task T2_tenant_setting_does_not_leak_to_the_next_user_of_a_pooled_connection()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        var dataSource = pooled.Api.Services.GetRequiredService<NpgsqlDataSource>();

        await pooled.Lock.WaitAsync(Token);
        try
        {
            var asA = await SnapshotAsync(tenantA.TenantId);

            await using (var reused = await dataSource.OpenConnectionAsync(Token))
            {
                Assert.Equal(asA.BackendPid, await reused.ScalarAsync<int>("SELECT pg_backend_pid()", null, Token));
                Assert.True(string.IsNullOrEmpty(await reused.ScalarAsync<string?>("SELECT current_setting('app.tenant_id', true)", null, Token)));
                Assert.Equal(0L, await reused.ScalarAsync<long>("SELECT count(*) FROM platform.properties", null, Token));
            }

            var asB = await SnapshotAsync(tenantB.TenantId);

            Assert.Equal(asA.BackendPid, asB.BackendPid);
            Assert.Equal([tenantA.PropertyId.Value], asA.VisiblePropertyIds);
            Assert.Equal([tenantB.PropertyId.Value], asB.VisiblePropertyIds);
        }
        finally
        {
            pooled.Lock.Release();
        }
    }

    [Fact]
    public async Task Session_level_set_would_leak_on_this_pool()
    {
        // Rule verification: the setup above really would expose a leak, so its green result means something.
        var tenant = await database.CreateTenantAsync(Token);
        var dataSource = pooled.Api.Services.GetRequiredService<NpgsqlDataSource>();

        await pooled.Lock.WaitAsync(Token);
        try
        {
            await using (var first = await dataSource.OpenConnectionAsync(Token))
            {
                await first.ExecuteAsync($"SELECT set_config('app.tenant_id', '{tenant.TenantId}', false)", null, Token);
            }

            await using var second = await dataSource.OpenConnectionAsync(Token);
            try
            {
                Assert.Equal([tenant.PropertyId.Value], await second.ScalarAsync<Guid[]>("SELECT array_agg(id) FROM platform.properties", null, Token));
            }
            finally
            {
                await second.ExecuteAsync("RESET app.tenant_id", null, Token);
            }
        }
        finally
        {
            pooled.Lock.Release();
        }
    }

    private async Task<SessionSnapshot> SnapshotAsync(TenantId tenantId)
    {
        using var client = pooled.Api.CreateClient().AsTenant(tenantId);
        return await client.GetFromJsonAsync<SessionSnapshot>(ProbeApi.SessionRoute, Token)
            ?? throw new InvalidOperationException("Empty response.");
    }

    /// <summary>The probe API with a pool of one connection and no reset on close.</summary>
    public sealed class SingleConnectionApi(PostgresFixture database) : IAsyncLifetime
    {
        public ApiFactory Api { get; } = ProbeApi.Create(
            database,
            database.AppConnectionStringWith(builder =>
            {
                builder.MaxPoolSize = 1;
                builder.NoResetOnClose = true;
            }));

        /// <summary>Tests of this class share one connection; they take turns.</summary>
        public SemaphoreSlim Lock { get; } = new(1, 1);

        public ValueTask InitializeAsync() => new(Api.StartAsync());

        public async ValueTask DisposeAsync()
        {
            Lock.Dispose();
            await Api.DisposeAsync();
        }
    }
}
