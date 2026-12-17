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
    public void Only_infrastructure_probes_the_sign_in_flow_own_permissions_the_realtime_hub_the_public_demo_and_the_deployment_kind_are_exempt()
    {
        var exempt = Endpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<PermissionExemptionMetadata>() is not null)
            .Select(Describe)
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "ANY /health/live",
                "ANY /health/ready",
                "ANY /hubs/ops",
                "ANY /hubs/ops/negotiate",
                "DELETE /api/demo/sandboxes/{sandboxId:guid}",
                "DELETE /api/sessions/current",
                "GET /api/demo/sandboxes/{sandboxId:guid}",
                "GET /api/demo/sandboxes/{sandboxId:guid}/diagnostics/rls",
                "GET /api/deployment",
                "GET /api/me/permissions",
                "POST /api/demo/sandboxes/",
                "POST /api/demo/sandboxes/{sandboxId:guid}/switch-role",
                "POST /api/sessions/",
                "POST /api/sessions/current/refresh",
                "POST /api/sessions/current/select-property",
            ],
            exempt);
    }

    private List<RouteEndpoint> Endpoints() =>
        [.. database.Api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()];

    private static string Describe(RouteEndpoint endpoint) =>
        $"{string.Join(',', endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["ANY"])} {endpoint.RoutePattern.RawText}";
}
