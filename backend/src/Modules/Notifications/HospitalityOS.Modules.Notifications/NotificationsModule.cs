using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Messaging;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.Modules.Notifications.Features;
using HospitalityOS.Modules.Notifications.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.Modules.Notifications;

/// <summary>
/// Composition entry point of the Notifications module (schema `notifications`, docs/03-modules/notifications.md):
/// in-app notifications built from other modules' events (task 2.7). The only public type of the module project.
/// </summary>
public static class NotificationsModule
{
    /// <summary>
    /// Registers the module's handlers, <c>NotificationsDbContext</c> (schema <c>notifications</c>) and its inbox with the
    /// consumers. No outbox in v0.1. Requires <c>AddPersistence()</c>, <c>AddMessaging()</c>, <c>AddRealtime()</c>,
    /// Identity and PropertySetup.
    /// </summary>
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<Notifier>();
        return services
            .AddModuleDbContext<NotificationsDbContext>(NotificationsDbContext.Schema)
            .AddModuleMessaging(NotificationsDbContext.Schema, hasOutbox: false, consumerAssembly: typeof(NotificationsModule).Assembly)
            .AddRequestHandlers(typeof(NotificationsModule).Assembly);
    }

    /// <summary>Maps <c>/api/notifications</c>.</summary>
    public static IEndpointRouteBuilder MapNotificationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        NotificationEndpoints.Map(endpoints.MapGroup("/api/notifications").WithTags("Notifications"));
        return endpoints;
    }
}
