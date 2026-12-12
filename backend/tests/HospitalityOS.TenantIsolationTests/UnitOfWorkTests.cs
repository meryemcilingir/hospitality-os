using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.IntegrationTests;
using HospitalityOS.TenantIsolationTests.Probes;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace HospitalityOS.TenantIsolationTests;

/// <summary>
/// The dispatcher's transaction behaviours (task 0.6): every command and query runs in a unit of work on the
/// application role with <c>app.tenant_id</c> set; commands commit only on success; queries are read-only; without a
/// tenant context nothing reaches the database (T1, fail closed).
/// </summary>
public sealed class UnitOfWorkTests(PostgresFixture database, ProbeApiFixture probe) : IClassFixture<ProbeApiFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task T1_command_without_tenant_context_fails_closed_before_its_handler_runs()
    {
        await using var scope = probe.Api.Services.CreateAsyncScope();
        var calls = scope.ServiceProvider.GetRequiredService<ProbeCalls>().Count;

        await Assert.ThrowsAsync<MissingTenantContextException>(
            () => Dispatcher(scope).SendAsync(new InsertProbeProperty(Guid.CreateVersion7(), ProbeOutcome.Succeed), Token));

        Assert.Equal(calls, scope.ServiceProvider.GetRequiredService<ProbeCalls>().Count);
    }

    [Fact]
    public async Task T1_query_without_tenant_context_fails_closed()
    {
        await using var scope = probe.Api.Services.CreateAsyncScope();

        await Assert.ThrowsAsync<MissingTenantContextException>(() => Dispatcher(scope).QueryAsync(new GetSessionSnapshot(), Token));
    }

    [Fact]
    public async Task Command_runs_as_app_role_in_a_read_write_transaction_with_the_scope_tenant()
    {
        var tenant = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(tenant);

        var snapshot = (await Dispatcher(scope).SendAsync(new CaptureSessionSnapshot(), Token)).Value;

        Assert.Equal(DatabaseRoles.App, snapshot.CurrentUser);
        Assert.Equal(tenant.TenantId.ToString(), snapshot.TenantSetting);
        Assert.False(snapshot.ReadOnly);
        Assert.Equal([tenant.PropertyId.Value], snapshot.VisiblePropertyIds);
    }

    [Fact]
    public async Task Query_runs_in_a_read_only_transaction_with_the_scope_tenant()
    {
        var tenant = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(tenant);

        var snapshot = (await Dispatcher(scope).QueryAsync(new GetSessionSnapshot(), Token)).Value;

        Assert.True(snapshot.ReadOnly);
        Assert.Equal(tenant.TenantId.ToString(), snapshot.TenantSetting);
    }

    [Fact]
    public async Task Query_that_writes_is_rejected_by_the_database()
    {
        var tenant = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(tenant);

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => Dispatcher(scope).QueryAsync(new WriteFromQuery(Guid.CreateVersion7()), Token));

        Assert.Equal(PostgresErrorCodes.ReadOnlySqlTransaction, exception.SqlState);
    }

    [Fact]
    public async Task Successful_command_is_committed()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var propertyId = Guid.CreateVersion7();

        await using (var scope = ScopeFor(tenant))
        {
            var result = await Dispatcher(scope).SendAsync(new InsertProbeProperty(propertyId, ProbeOutcome.Succeed), Token);
            Assert.True(result.IsSuccess);
        }

        Assert.True(await PropertyExistsAsync(tenant, propertyId));
    }

    [Fact]
    public async Task Command_returning_a_failure_is_rolled_back()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var propertyId = Guid.CreateVersion7();

        await using (var scope = ScopeFor(tenant))
        {
            var result = await Dispatcher(scope).SendAsync(new InsertProbeProperty(propertyId, ProbeOutcome.Fail), Token);
            Assert.Equal("testing.probe_failed", result.Error.Code);
        }

        Assert.False(await PropertyExistsAsync(tenant, propertyId));
    }

    [Fact]
    public async Task Command_throwing_an_exception_is_rolled_back()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var propertyId = Guid.CreateVersion7();

        await using (var scope = ScopeFor(tenant))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => Dispatcher(scope).SendAsync(new InsertProbeProperty(propertyId, ProbeOutcome.Throw), Token));
        }

        Assert.False(await PropertyExistsAsync(tenant, propertyId));
    }

    [Fact]
    public async Task Sequential_units_of_work_in_one_scope_each_get_a_fresh_transaction()
    {
        var tenant = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(tenant);

        var first = (await Dispatcher(scope).SendAsync(new CaptureSessionSnapshot(), Token)).Value;
        var second = (await Dispatcher(scope).QueryAsync(new GetSessionSnapshot(), Token)).Value;

        Assert.Equal(first.BackendPid, second.BackendPid);
        Assert.False(first.ReadOnly);
        Assert.True(second.ReadOnly);
    }

    [Fact]
    public async Task T7_tenantless_request_runs_without_the_scope_tenant()
    {
        // ADR-0013: even when the caller's token carries a tenant, a tenant-less request sees no tenant row.
        var tenant = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(tenant);

        var snapshot = (await Dispatcher(scope).QueryAsync(new GetTenantlessSnapshot(), Token)).Value;

        Assert.Equal(DatabaseRoles.App, snapshot.CurrentUser);
        Assert.True(string.IsNullOrEmpty(snapshot.TenantSetting));
        Assert.True(string.IsNullOrEmpty(snapshot.UserSetting));
        Assert.True(snapshot.ReadOnly);
        Assert.Empty(snapshot.VisiblePropertyIds);
    }

    [Fact]
    public async Task Tenantless_request_without_any_tenant_context_does_not_fail_closed()
    {
        await using var scope = probe.Api.Services.CreateAsyncScope();

        var snapshot = (await Dispatcher(scope).QueryAsync(new GetTenantlessSnapshot(), Token)).Value;

        Assert.True(string.IsNullOrEmpty(snapshot.TenantSetting));
    }

    [Fact]
    public async Task Act_as_user_reveals_only_that_users_memberships_for_the_rest_of_the_unit_of_work()
    {
        var tenant = await database.CreateTenantAsync(Token);
        var userA = await database.CreateStaffAsync(tenant, "REC", Token);
        await database.CreateStaffAsync(tenant, "GM", Token);
        await using var scope = probe.Api.Services.CreateAsyncScope();

        var visible = (await Dispatcher(scope).SendAsync(new ActAsUserProbe(userA.UserId), Token)).Value;
        var afterwards = (await Dispatcher(scope).QueryAsync(new GetTenantlessSnapshot(), Token)).Value;

        Assert.Equal([userA.UserId], visible);
        Assert.True(string.IsNullOrEmpty(afterwards.UserSetting));
    }

    [Fact]
    public async Task Act_as_user_is_rejected_in_a_tenant_unit_of_work()
    {
        var tenant = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(tenant);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Dispatcher(scope).SendAsync(new ActAsUserInTenantCommand(Guid.CreateVersion7()), Token));
    }

    [Fact]
    public async Task Acting_user_cannot_change_within_a_unit_of_work()
    {
        await using var scope = probe.Api.Services.CreateAsyncScope();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Dispatcher(scope).SendAsync(new ActAsUserProbe(Guid.CreateVersion7(), Twice: true), Token));
    }

    private static IDispatcher Dispatcher(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<IDispatcher>();

    private AsyncServiceScope ScopeFor(SeededTenant tenant)
    {
        var scope = probe.Api.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Set(tenant.TenantId, tenant.PropertyId);
        return scope;
    }

    private async Task<bool> PropertyExistsAsync(SeededTenant tenant, Guid propertyId)
    {
        await using var connection = new NpgsqlConnection(database.AppConnectionString);
        await connection.OpenAsync(Token);
        await using var transaction = await connection.BeginTransactionAsync(Token);
        await connection.ExecuteAsync($"SELECT set_config('app.tenant_id', '{tenant.TenantId}', true)", transaction, Token);
        return await connection.ScalarAsync<bool>($"SELECT EXISTS (SELECT 1 FROM platform.properties WHERE id = '{propertyId}')", transaction, Token);
    }
}
