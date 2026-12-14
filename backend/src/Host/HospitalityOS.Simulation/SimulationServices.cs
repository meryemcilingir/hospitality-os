using HospitalityOS.BuildingBlocks.Time;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HospitalityOS.Simulation;

public static class SimulationServices
{
    /// <summary>
    /// Replaces the application's <see cref="IClock"/> with <paramref name="clock"/> and validates access-token lifetimes
    /// against it (JWT bearer otherwise uses real time, and a token issued at a virtual instant in the past would be expired).
    /// </summary>
    public static IServiceCollection AddVirtualClock(this IServiceCollection services, VirtualClock clock)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(clock);

        services.Replace(ServiceDescriptor.Singleton<IClock>(clock));
        services.TryAddSingleton(clock);
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, bearer =>
        {
            var skew = bearer.TokenValidationParameters.ClockSkew;
            bearer.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = clock.UtcNow.UtcDateTime;
                return (notBefore is null || notBefore.Value <= now + skew) && expires is { } until && until >= now - skew;
            };
        });

        return services;
    }
}
