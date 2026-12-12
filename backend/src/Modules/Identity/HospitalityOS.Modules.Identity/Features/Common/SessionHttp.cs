using HospitalityOS.BuildingBlocks.Infrastructure.Http;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.Identity.Infrastructure.Tokens;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>HTTP side of the session endpoints: tokens are never cached, the refresh token goes only into the cookie.</summary>
internal static class SessionHttp
{
    public const string RoutePrefix = "/api/sessions";

    /// <summary>The reason every session endpoint carries instead of a permission (ADR-0013).</summary>
    public const string ExemptionReason = "Sign-in flow (ADR-0013): runs before a tenant and permissions exist.";

    public static IResult SignedIn(HttpContext http, Result<SessionOutcome<SignedIn>> result, bool clearCookieOnRejection)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(result);
        NoStore(http);

        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        if (result.Value.Rejection is { } rejection)
        {
            if (clearCookieOnRejection)
            {
                RefreshTokenCookie.Delete(http.Response);
            }

            return rejection.ToProblem();
        }

        var signedIn = result.Value.Value!;
        RefreshTokenCookie.Append(http.Response, signedIn.RefreshToken, signedIn.RefreshTokenExpiresAt);
        return TypedResults.Ok(signedIn.Response);
    }

    public static void NoStore(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.Headers[HeaderNames.CacheControl] = "no-store";
        http.Response.Headers[HeaderNames.Pragma] = "no-cache";
    }
}
