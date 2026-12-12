using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.Modules.Identity.Features.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Identity.Features.SelectProperty;

internal static class SelectPropertyEndpoint
{
    /// <summary><c>POST /api/sessions/current/select-property</c>: any signed-in user, with or without a tenant; 200, 401 or 403.</summary>
    public static void Map(IEndpointRouteBuilder sessions) =>
        sessions.MapPost(
                "/current/select-property",
                async (SelectProperty request, IDispatcher dispatcher, HttpContext http, CancellationToken cancellationToken) =>
                {
                    SessionHttp.NoStore(http);
                    return (await dispatcher.SendAsync(request, cancellationToken)).ToHttpResult();
                })
            .WithName("SelectProperty")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthenticatedWithoutPermission(SessionHttp.ExemptionReason);
}
