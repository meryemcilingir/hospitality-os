using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.Modules.Identity.Features.Common;
using HospitalityOS.Modules.Identity.Infrastructure.Tokens;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Identity.Features.RefreshSession;

internal static class RefreshSessionEndpoint
{
    /// <summary><c>POST /api/sessions/current/refresh</c>: reads the refresh cookie; 200 with a new access token and cookie, or 401.</summary>
    public static void Map(IEndpointRouteBuilder sessions) =>
        sessions.MapPost(
                "/current/refresh",
                async (IDispatcher dispatcher, HttpContext http, CancellationToken cancellationToken) =>
                {
                    if (RefreshTokenCookie.Read(http.Request) is not { } refreshToken)
                    {
                        SessionHttp.NoStore(http);
                        return IdentityErrors.InvalidRefreshToken.ToProblem();
                    }

                    var result = await dispatcher.SendAsync(new RefreshSession(refreshToken), cancellationToken);
                    return SessionHttp.SignedIn(http, result, clearCookieOnRejection: true);
                })
            .WithName("RefreshSession")
            .Produces<SessionResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(RateLimitPolicies.Refresh)
            .AllowAnonymousWithoutPermission(SessionHttp.ExemptionReason);
}
