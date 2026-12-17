using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;

namespace HospitalityOS.Api.Hosting;

// What the UI needs to know about this deployment before anyone signs in. Demo: the hosted demo (environment "Demo"),
// where the UI shows a permanent notice that the data is made up and resets and that no real personal data belongs there.
// Plain comments on purpose: XML docs of the API host become descriptions in the OpenAPI contract.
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
