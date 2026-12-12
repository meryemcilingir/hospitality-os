using HospitalityOS.BuildingBlocks.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.BuildingBlocks.Tests.Tenancy;

public sealed class TenantContextTests
{
    private static readonly TenantId _tenant = new(Guid.CreateVersion7());

    [Fact]
    public void T1_empty_context_fails_closed_when_a_tenant_is_required()
    {
        ITenantContext context = new TenantContext();

        Assert.Null(context.TenantId);
        Assert.Throws<MissingTenantContextException>(() => context.RequireTenantId());
    }

    [Fact]
    public void Set_context_exposes_tenant_and_property()
    {
        var property = new PropertyId(Guid.CreateVersion7());
        var context = new TenantContext();

        context.Set(_tenant, property);

        Assert.Equal(_tenant, ((ITenantContext)context).RequireTenantId());
        Assert.Equal(property, context.PropertyId);
    }

    [Fact]
    public void Tenant_cannot_change_once_set()
    {
        var context = new TenantContext();
        context.Set(_tenant, null);

        Assert.Throws<InvalidOperationException>(() => context.Set(new TenantId(Guid.CreateVersion7()), null));
        Assert.Equal(_tenant, context.TenantId);
    }

    [Fact]
    public void Empty_ids_are_rejected()
    {
        var context = new TenantContext();

        Assert.Throws<ArgumentException>(() => context.Set(new TenantId(Guid.Empty), null));
        Assert.Throws<ArgumentException>(() => context.Set(_tenant, new PropertyId(Guid.Empty)));
        Assert.Null(context.TenantId);
    }

    [Fact]
    public void Context_is_scoped_and_the_interface_resolves_to_the_same_instance()
    {
        using var provider = new ServiceCollection().AddTenantContext().BuildServiceProvider(validateScopes: true);
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        first.ServiceProvider.GetRequiredService<TenantContext>().Set(_tenant, null);

        Assert.Equal(_tenant, first.ServiceProvider.GetRequiredService<ITenantContext>().TenantId);
        Assert.Null(second.ServiceProvider.GetRequiredService<ITenantContext>().TenantId);
    }

    [Fact]
    public void New_ids_are_version_7_and_take_their_time_from_the_given_clock_value()
    {
        var now = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

        var id = TenantId.New(now).Value;

        Assert.Equal(7, id.Version);
        Assert.Equal(now.ToUnixTimeMilliseconds(), Convert.ToInt64(id.ToString("N")[..12], 16));
    }
}
