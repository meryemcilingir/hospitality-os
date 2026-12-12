using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.IntegrationTests;

/// <summary>
/// Test-only endpoints that run through the API's <b>whole</b> pipeline with their own metadata (permission policies,
/// <c>AllowAnonymous</c>). A middleware in front of the host's pipeline selects the matching test endpoint; the host's
/// routing then keeps it (it never re-matches a request that already has an endpoint), so authentication, tenant
/// context and authorization judge it like a real endpoint, and the host's endpoint middleware executes it.
/// </summary>
/// <remarks>Exact route match only (no route parameters); enough for probes.</remarks>
public static class TestEndpoints
{
    public static void Add(IServiceCollection services, Action<IEndpointRouteBuilder> map)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(map);
        services.AddSingleton<IStartupFilter>(new Filter(map));
    }

    private sealed class Filter(Action<IEndpointRouteBuilder> map) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            var routes = new RouteBuilder(app);
            map(routes);
            var endpoints = new Lazy<List<RouteEndpoint>>(() => [.. routes.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()]);

            app.Use((context, nextMiddleware) =>
            {
                var match = endpoints.Value.FirstOrDefault(endpoint => Matches(endpoint, context.Request));
                if (match is not null)
                {
                    context.SetEndpoint(match);
                }

                return nextMiddleware(context);
            });
            next(app);
        };

        private static bool Matches(RouteEndpoint endpoint, HttpRequest request)
        {
            var route = "/" + endpoint.RoutePattern.RawText?.TrimStart('/');
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
            return string.Equals(route, request.Path.Value, StringComparison.OrdinalIgnoreCase)
                && (methods is null || methods.Contains(request.Method, StringComparer.OrdinalIgnoreCase));
        }
    }

    private sealed class RouteBuilder(IApplicationBuilder app) : IEndpointRouteBuilder
    {
        public IServiceProvider ServiceProvider => app.ApplicationServices;

        public ICollection<EndpointDataSource> DataSources { get; } = [];

        public IApplicationBuilder CreateApplicationBuilder() => app.New();
    }
}
