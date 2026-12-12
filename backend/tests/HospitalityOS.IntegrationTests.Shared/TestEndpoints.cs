using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.IntegrationTests;

/// <summary>
/// Test-only endpoints that run through the API's <b>whole</b> pipeline with their own metadata (permission policies,
/// <c>AllowAnonymous</c>). A middleware in front of the host's pipeline selects the matching test endpoint; the host's
/// routing then keeps it (it never re-matches a request that already has an endpoint), so authentication, tenant
/// context and authorization judge it like a real endpoint, and the host's endpoint middleware executes it.
/// </summary>
/// <remarks>Route templates with parameters are matched like routing does (first match wins); constraints are ignored.</remarks>
public static class TestEndpoints
{
    /// <returns>The mapped endpoints, available once the host has started (e.g. for the isolation suite).</returns>
    public static TestEndpointSource Add(IServiceCollection services, Action<IEndpointRouteBuilder> map)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(map);
        var source = new TestEndpointSource();
        services.AddSingleton<IStartupFilter>(new Filter(map, source));
        return source;
    }

    private sealed class Filter(Action<IEndpointRouteBuilder> map, TestEndpointSource source) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            var routes = new RouteBuilder(app);
            map(routes);
            var endpoints = new Lazy<List<RouteEndpoint>>(() => [.. routes.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()]);
            source.Resolve = () => endpoints.Value;

            app.Use((context, nextMiddleware) =>
            {
                foreach (var endpoint in endpoints.Value)
                {
                    if (TryMatch(endpoint, context.Request, out var values))
                    {
                        context.Request.RouteValues = values;
                        context.SetEndpoint(endpoint);
                        break;
                    }
                }

                return nextMiddleware(context);
            });
            next(app);
        };

        private static bool TryMatch(RouteEndpoint endpoint, HttpRequest request, out RouteValueDictionary values)
        {
            values = [];
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
            if (methods is not null && !methods.Contains(request.Method, StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }

            var matcher = new TemplateMatcher(new RouteTemplate(endpoint.RoutePattern), []);
            return matcher.TryMatch(request.Path, values);
        }
    }

    private sealed class RouteBuilder(IApplicationBuilder app) : IEndpointRouteBuilder
    {
        public IServiceProvider ServiceProvider => app.ApplicationServices;

        public ICollection<EndpointDataSource> DataSources { get; } = [];

        public IApplicationBuilder CreateApplicationBuilder() => app.New();
    }
}

/// <summary>The endpoints registered through <see cref="TestEndpoints.Add"/>.</summary>
public sealed class TestEndpointSource
{
    internal Func<IReadOnlyList<RouteEndpoint>>? Resolve { get; set; }

    public IReadOnlyList<RouteEndpoint> Endpoints =>
        Resolve?.Invoke() ?? throw new InvalidOperationException("The host has not been started yet.");
}
