using System.Security.Claims;
using HospitalityOS.BuildingBlocks.Security;
using Microsoft.AspNetCore.Http;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Security;

/// <summary>
/// <see cref="ICurrentUser"/> from the authenticated principal of the HTTP request. Malformed claims count as absent
/// (fail closed); a scope without an HTTP request is anonymous.
/// </summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public UserId? UserId => ReadId(AuthClaimTypes.Subject) is { } id ? new UserId(id) : null;

    public Guid? SessionId => ReadId(AuthClaimTypes.Session);

    public bool IsPlatformAdmin => User?.FindAll(AuthClaimTypes.PlatformAdmin).ToList() is [{ Value: "true" }];

    private Guid? ReadId(string claimType)
    {
        var claims = User?.FindAll(claimType).ToList();
        return claims is [var claim] && Guid.TryParse(claim.Value, out var id) && id != Guid.Empty ? id : null;
    }
}
