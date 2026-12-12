using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HospitalityOS.BuildingBlocks.Tenancy;

public static class TenancyServiceCollectionExtensions
{
    /// <summary>Registers the scoped <see cref="TenantContext"/>, also as <see cref="ITenantContext"/>. Safe to call more than once.</summary>
    public static IServiceCollection AddTenantContext(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<TenantContext>();
        services.TryAddScoped<ITenantContext>(provider => provider.GetRequiredService<TenantContext>());

        return services;
    }
}
