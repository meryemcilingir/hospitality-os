using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HospitalityOS.BuildingBlocks.Dispatching;

public static class DispatcherServiceCollectionExtensions
{
    /// <summary>
    /// Registers the dispatcher and the outer pipeline: logging → validation. The transaction behaviours (innermost,
    /// task 0.6) are registered by <c>AddPersistence()</c> in BuildingBlocks.Infrastructure, which must be called after
    /// this method; idempotency follows in task 0.9. Safe to call more than once.
    /// </summary>
    public static IServiceCollection AddDispatcher(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<IDispatcher, Dispatcher>();

        // Registration order is pipeline order (outermost first).
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));

        return services;
    }

    /// <summary>
    /// Registers every command/query handler and FluentValidation validator in <paramref name="assembly"/>, including
    /// internal ones (modules keep them internal). A second handler for the same request type fails fast.
    /// </summary>
    public static IServiceCollection AddRequestHandlers(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        var handlerTypes = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false });

        foreach (var implementation in handlerTypes)
        {
            var handlerInterfaces = implementation.GetInterfaces()
                .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IRequestHandler<,>));

            foreach (var handlerInterface in handlerInterfaces)
            {
                var existing = services.FirstOrDefault(descriptor => descriptor.ServiceType == handlerInterface);
                if (existing is not null)
                {
                    throw new InvalidOperationException(
                        $"'{handlerInterface.GenericTypeArguments[0].FullName}' has two handlers: " +
                        $"'{existing.ImplementationType?.FullName}' and '{implementation.FullName}'. A request has exactly one handler.");
                }

                services.AddScoped(handlerInterface, implementation);
            }
        }

        services.AddValidatorsFromAssembly(assembly, ServiceLifetime.Scoped, includeInternalTypes: true);

        return services;
    }
}
