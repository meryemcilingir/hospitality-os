using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.IntegrationTests;
using HospitalityOS.Modules.Platform.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Platform.Tests;

/// <summary>
/// Rule T1, application layer on its own: the EF Core global query filters. These tests connect as the bootstrap
/// superuser, which bypasses RLS, so any isolation they observe comes from the filters alone.
/// </summary>
public sealed class TenantQueryFilterTests(PostgresFixture database)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task T1_query_filter_returns_only_rows_of_the_context_tenant()
    {
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        var context = new TenantContext();
        context.Set(tenantA.TenantId, null);
        await using var platform = CreateContext(context);

        var tenants = await platform.Tenants.Select(tenant => tenant.Id).ToListAsync(Token);
        var properties = await platform.Properties.Select(property => property.Id).ToListAsync(Token);

        Assert.Equal([tenantA.TenantId], tenants);
        Assert.Equal([tenantA.PropertyId], properties);
        Assert.DoesNotContain(tenantB.PropertyId, properties);
    }

    [Fact]
    public async Task T1_query_filter_without_tenant_context_returns_no_rows()
    {
        await database.CreateTenantAsync(Token);
        await using var platform = CreateContext(new TenantContext());

        Assert.Equal(0, await platform.Tenants.CountAsync(Token));
        Assert.Equal(0, await platform.Properties.CountAsync(Token));
    }

    [Fact]
    public async Task Superuser_connection_really_bypasses_rls()
    {
        // Rule verification for the two tests above: without the filter the same connection sees every tenant.
        var tenantA = await database.CreateTenantAsync(Token);
        var tenantB = await database.CreateTenantAsync(Token);
        await using var platform = CreateContext(new TenantContext());

        var properties = await platform.Properties.IgnoreQueryFilters().Select(property => property.Id).ToListAsync(Token);

        Assert.Contains(tenantA.PropertyId, properties);
        Assert.Contains(tenantB.PropertyId, properties);
    }

    private PlatformDbContext CreateContext(ITenantContext tenantContext)
    {
        var options = new DbContextOptionsBuilder<PlatformDbContext>();
        ModuleDbContextOptions.Configure(options, database.SuperuserConnectionString, PlatformDbContext.Schema);
        return new PlatformDbContext(options.Options, tenantContext);
    }
}
