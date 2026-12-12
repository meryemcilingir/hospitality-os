using HospitalityOS.BuildingBlocks.Dispatching;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.Modules.Platform;

/// <summary>
/// Composition entry point of the Platform module (schema `platform`, docs/03-modules/platform.md). The only public type of the
/// module project; the host calls it, other modules never do (they use HospitalityOS.Modules.Platform.Contracts).
/// </summary>
public static class PlatformModule
{
    /// <summary>Registers the module's handlers and validators. Persistence and consumers follow in later tasks.</summary>
    public static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddRequestHandlers(typeof(PlatformModule).Assembly);
    }

    /// <summary>
    /// Maps the module's endpoints. Routes are REST resources (<c>/api/rooms</c>), not module prefixes
    /// (conventions.md §3); every endpoint declares a permission (task 0.7). None yet.
    /// </summary>
    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        return endpoints;
    }
}
