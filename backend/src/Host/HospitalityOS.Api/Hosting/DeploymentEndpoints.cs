using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;

namespace HospitalityOS.Api.Hosting;

/// <summary>What the UI needs to know about this deployment before anyone signs in.</summary>
/// <param name="Demo">The hosted demo (environment <c>Demo</c>): the UI shows a permanent notice that the data is
/// made up and resets, and that no real personal data belongs there.</param>
internal sealed record DeploymentResponse(bool Demo);

internal static class DeploymentEndpoints
{
    private const string Exemption = "Deployment kind for the UI before sign-in (demo notice): one boolean, no tenant data.";

    public static IEndpointRouteBuilder MapDeploymentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(
                "/api/deployment",
                (IHostEnvironment environment) => TypedResults.Ok(new DeploymentResponse(DemoEnvironment.IsDemo(environment))))
            .WithName("GetDeployment")
            .WithTags("Deployment")
            .AllowAnonymousWithoutPermission(Exemption);
        return endpoints;
    }
}
