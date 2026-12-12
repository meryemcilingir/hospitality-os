using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.Modules.Identity.Features.Common;
using HospitalityOS.Modules.Identity.Infrastructure.Tokens;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Identity.Features.Logout;

internal static class LogoutEndpoint
{
    /// <summary><c>DELETE /api/sessions/current</c>: 204 and the refresh cookie is cleared, whatever the session state.</summary>
    public static void Map(IEndpointRouteBuilder sessions) =>
        sessions.MapDelete(
                "/current",
                async (IDispatcher dispatcher, HttpContext http, CancellationToken cancellationToken) =>
                {
                    var result = await dispatcher.SendAsync(new Logout(RefreshTokenCookie.Read(http.Request)), cancellationToken);
                    RefreshTokenCookie.Delete(http.Response);
                    SessionHttp.NoStore(http);
                    return result.ToHttpResult();
                })
            .WithName("Logout")
            .AllowAnonymousWithoutPermission(SessionHttp.ExemptionReason);
}
