using HospitalityOS.BuildingBlocks.Dispatching;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.Modules.Identity;

/// <summary>
/// Composition entry point of the Identity module (schema `identity`, docs/03-modules/identity.md). The only public type of the
/// module project; the host calls it, other modules never do (they use HospitalityOS.Modules.Identity.Contracts).
/// </summary>
public static class IdentityModule
{
    /// <summary>Registers the module's handlers and validators. Persistence and consumers follow in later tasks.</summary>
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddRequestHandlers(typeof(IdentityModule).Assembly);
    }

    /// <summary>
    /// Maps the module's endpoints. Routes are REST resources (<c>/api/rooms</c>), not module prefixes
    /// (conventions.md §3); every endpoint declares a permission (task 0.7). None yet.
    /// </summary>
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        return endpoints;
    }
}
