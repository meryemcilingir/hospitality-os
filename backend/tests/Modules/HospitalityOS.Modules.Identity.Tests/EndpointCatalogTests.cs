using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.IntegrationTests;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.Modules.Identity.Tests;

/// <summary>
/// The startup check over the real API (task 0.7): the host started, so every endpoint declares a permission or an
/// exemption; the exemptions are pinned, so a new one is a reviewed change.
/// </summary>
public sealed class EndpointCatalogTests(PostgresFixture database)
{
    [Fact]
    public void Every_endpoint_of_the_api_declares_a_permission_or_an_exemption()
    {
        var endpoints = Endpoints();

        Assert.NotEmpty(endpoints);
        Assert.Empty(EndpointPermissionVerifier.FindViolations(endpoints));
    }

    [Fact]
    public void Only_infrastructure_probes_and_the_sign_in_flow_are_exempt()
    {
        var exempt = Endpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<PermissionExemptionMetadata>() is not null)
            .Select(Describe)
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "DELETE /api/sessions/current",
                "GET /health/live",
                "GET /health/ready",
                "POST /api/sessions/",
                "POST /api/sessions/current/refresh",
                "POST /api/sessions/current/select-property",
            ],
            exempt);
    }

    private List<RouteEndpoint> Endpoints() =>
        [.. database.Api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()];

    private static string Describe(RouteEndpoint endpoint) =>
        $"{string.Join(',', endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])} {endpoint.RoutePattern.RawText}";
}
