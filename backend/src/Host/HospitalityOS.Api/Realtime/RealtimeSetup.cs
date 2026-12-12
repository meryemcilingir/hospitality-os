using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Realtime;

namespace HospitalityOS.Api.Realtime;

internal static class RealtimeSetup
{
    /// <summary>SignalR (single instance; a Redis backplane only when scaling out, realtime.md §7) and the notifier.</summary>
    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddScoped<IRealtimeNotifier, SignalRRealtimeNotifier>();
        return services;
    }

    /// <summary>
    /// Maps <see cref="OperationsHub"/>: authenticated staff with a tenant (negotiate and connect); no single
    /// permission, because groups are derived from the caller's permissions per connection.
    /// </summary>
    public static IEndpointRouteBuilder MapRealtimeHubs(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<OperationsHub>(OperationsHub.Route)
            .RequireTenantWithoutPermission("Realtime channel: groups follow the caller's permissions per connection (realtime.md §3).");
        return endpoints;
    }
}
