using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.Modules.Identity.Features.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Identity.Features.Login;

internal static class LoginEndpoint
{
    /// <summary><c>POST /api/sessions</c>: 200 with the access token (refresh token as cookie), 401, 403, 400 or 429 (per IP).</summary>
    public static void Map(IEndpointRouteBuilder sessions) =>
        sessions.MapPost(
                string.Empty,
                async (Login request, IDispatcher dispatcher, HttpContext http, CancellationToken cancellationToken) =>
                    SessionHttp.SignedIn(http, await dispatcher.SendAsync(request, cancellationToken), clearCookieOnRejection: false))
            .WithName("Login")
            .Produces<SessionResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(RateLimitPolicies.SignIn)
            .AllowAnonymousWithoutPermission(SessionHttp.ExemptionReason);
}
