using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.Modules.Identity.Features.Common;
using HospitalityOS.Modules.Platform.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalityOS.Modules.Identity.Features.SwitchDemoRole;

/// <summary>The role to sign in as, and in which of the sandbox's hotels (<c>Hotel</c> or <c>Sibling</c>).</summary>
internal sealed record SwitchDemoRoleBody(string Role, string? Hotel);

internal static class SwitchDemoRoleEndpoint
{
    public const string TokenHeader = "X-Demo-Token";

    /// <summary>
    /// <c>POST /api/demo/sandboxes/{sandboxId}/switch-role</c> with the demo token in <c>X-Demo-Token</c>: 200 with a
    /// session response (no refresh cookie), 404 for an unknown or expired sandbox or a wrong token, 400. Mapped only in
    /// demo mode (T6).
    /// </summary>
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        using var scope = endpoints.ServiceProvider.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<IDemoSandboxAccess>().Enabled)
        {
            return;
        }

        endpoints.MapPost(
                "/api/demo/sandboxes/{sandboxId:guid}/switch-role",
                async (Guid sandboxId, SwitchDemoRoleBody body, HttpContext http, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                {
                    SessionHttp.NoStore(http);
                    var request = new SwitchDemoRole(sandboxId, http.Request.Headers[TokenHeader], body.Role, body.Hotel ?? DemoRoles.Hotel);
                    return (await dispatcher.SendAsync(request, cancellationToken)).ToHttpResult();
                })
            .WithName("SwitchDemoRole")
            .WithTags("Demo")
            .Produces<SessionResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(RateLimitPolicies.Refresh)
            .AllowAnonymousWithoutPermission("Public demo: the visitor holds the sandbox's demo token, verified by the handler (ADR-0007, T6).");
    }
}
