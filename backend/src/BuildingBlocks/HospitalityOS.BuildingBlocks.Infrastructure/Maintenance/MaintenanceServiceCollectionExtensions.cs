using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Time;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Maintenance;

public static class MaintenanceServiceCollectionExtensions
{
    /// <summary>
    /// Scheduled maintenance (task 0.11b, ADR-0014) on the platform role. Call after <c>AddMessaging()</c>, which
    /// registers the <c>hos_platform</c> data source and the outbox registry.
    /// </summary>
    public static IServiceCollection AddMaintenance(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        if (!services.Any(descriptor => descriptor.ServiceType == typeof(PlatformDataSource)))
        {
            throw new InvalidOperationException("Call AddMessaging() before AddMaintenance(): maintenance uses the platform data source.");
        }

        services.AddOptions<MaintenanceOptions>().Bind(configuration.GetSection(MaintenanceOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.TryAddSingleton(provider => new MaintenanceTasks(
            provider.GetRequiredService<PlatformDataSource>(),
            provider.GetRequiredService<MessagingRegistry>(),
            provider.GetRequiredService<IOptions<MaintenanceOptions>>(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<ILogger<MaintenanceTasks>>()));

        if (configuration.GetSection(MaintenanceOptions.SectionName).GetValue(nameof(MaintenanceOptions.Enabled), defaultValue: true))
        {
            services.AddHostedService<MaintenanceService>();
        }

        return services;
    }
}
