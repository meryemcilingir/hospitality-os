using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.IntegrationTests;
using HospitalityOS.Modules.Platform.Domain.Properties;
using HospitalityOS.Modules.Platform.Domain.Tenants;
using HospitalityOS.Modules.Platform.Infrastructure;
using HospitalityOS.Testing.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.Modules.Platform.Tests;

/// <summary>PlatformDbContext inside the API's DI: unit of work, tenant interceptor and the round trip of the mapping.</summary>
public sealed class PlatformPersistenceTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tenant_and_property_written_in_a_unit_of_work_are_read_back_with_their_mapping()
    {
        // timestamptz stores microseconds, DateTimeOffset has 100 ns ticks: a whole-second clock keeps the round trip exact.
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 12, 9, 30, 0, TimeSpan.Zero));
        var tenant = Tenant.Create("  Aurora Group ", isDemo: false, clock);
        var property = Property.Create(tenant.Id, "Aurora Boutique Hotel", clock);

        await using (var scope = ScopeFor(tenant.Id))
        {
            var context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await using var unitOfWork = await scope.ServiceProvider.GetRequiredService<DbSession>().BeginAsync(TransactionMode.ReadWrite, Token);
            context.Tenants.Add(tenant);
            context.Properties.Add(property);
            await context.SaveChangesAsync(Token);
            await unitOfWork.CommitAsync(Token);
        }

        await using (var scope = ScopeFor(tenant.Id))
        {
            var context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await using var unitOfWork = await scope.ServiceProvider.GetRequiredService<DbSession>().BeginAsync(TransactionMode.ReadOnly, Token);

            var storedTenant = await context.Tenants.SingleAsync(Token);
            var storedProperty = await context.Properties.SingleAsync(Token);

            Assert.Equal((tenant.Id, "Aurora Group", TenantStatus.Active, false), (storedTenant.Id, storedTenant.Name, storedTenant.Status, storedTenant.IsDemo));
            Assert.Equal((property.Id, tenant.Id, PropertyStatus.Active), (storedProperty.Id, storedProperty.TenantId, storedProperty.Status));
            Assert.Equal(tenant.CreatedAt, storedTenant.CreatedAt);
        }
    }

    [Fact]
    public async Task DbContext_resolved_before_the_unit_of_work_begins_is_enlisted_in_it()
    {
        var seeded = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(seeded.TenantId);
        var context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();

        await using (await scope.ServiceProvider.GetRequiredService<DbSession>().BeginAsync(TransactionMode.ReadWrite, Token))
        {
            context.Properties.Add(Property.Create(seeded.TenantId, "Rolled back", database.Api.Services.GetRequiredService<IClock>()));
            await context.SaveChangesAsync(Token);
        }

        // Not committed: the context wrote inside the unit of work's transaction, which rolled back.
        await using var check = ScopeFor(seeded.TenantId);
        await using var _ = await check.ServiceProvider.GetRequiredService<DbSession>().BeginAsync(TransactionMode.ReadOnly, Token);
        Assert.Equal([seeded.PropertyId], await check.ServiceProvider.GetRequiredService<PlatformDbContext>().Properties.Select(p => p.Id).ToListAsync(Token));
    }

    [Fact]
    public async Task SaveChanges_outside_a_unit_of_work_sets_the_tenant_through_the_interceptor()
    {
        // EF starts its own transaction; only the interceptor's SET LOCAL lets the RLS WITH CHECK clause accept the row.
        var clock = database.Api.Services.GetRequiredService<IClock>();
        var tenant = Tenant.Create("Interceptor Hotels", isDemo: false, clock);

        await using var scope = ScopeFor(tenant.Id);
        var context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        context.Tenants.Add(tenant);
        context.Properties.Add(Property.Create(tenant.Id, "Interceptor Inn", clock));

        Assert.Equal(2, await context.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task SaveChanges_of_a_single_row_outside_a_unit_of_work_also_sets_the_tenant()
    {
        // EF Core would skip the transaction for one statement; ModuleDbContext forces it so the interceptor runs.
        var tenant = Tenant.Create("Single Row Hotels", isDemo: false, database.Api.Services.GetRequiredService<IClock>());

        await using var scope = ScopeFor(tenant.Id);
        var context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        context.Tenants.Add(tenant);

        Assert.Equal(1, await context.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task T1_SaveChanges_without_tenant_context_fails_closed()
    {
        var clock = database.Api.Services.GetRequiredService<IClock>();
        await using var scope = database.Api.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        context.Tenants.Add(Tenant.Create("Nobody's", isDemo: false, clock));

        await Assert.ThrowsAsync<MissingTenantContextException>(() => context.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task T1_query_outside_a_unit_of_work_is_rejected()
    {
        var seeded = await database.CreateTenantAsync(Token);
        await using var scope = ScopeFor(seeded.TenantId);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Properties.ToListAsync(Token));

        Assert.Contains("outside a transaction", exception.Message, StringComparison.Ordinal);
    }

    private AsyncServiceScope ScopeFor(TenantId tenantId)
    {
        var scope = database.Api.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Set(tenantId, null);
        return scope;
    }
}
