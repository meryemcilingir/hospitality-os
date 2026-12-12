using System.Security.Claims;
using HospitalityOS.BuildingBlocks.Security;
using Microsoft.AspNetCore.Http;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Security;

/// <summary>
/// The principal of a scope that is not an HTTP request of its own — a realtime hub invocation runs in a fresh scope
/// and sets the connection's principal here. HTTP requests leave it empty.
/// </summary>
public sealed class ScopePrincipal
{
    public ClaimsPrincipal? Principal { get; private set; }

    public void Set(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (Principal is not null && !ReferenceEquals(Principal, principal))
        {
            throw new InvalidOperationException("The scope principal is already set.");
        }

        Principal = principal;
    }
}

/// <summary>
/// <see cref="ICurrentUser"/> from the scope's principal (<see cref="ScopePrincipal"/>) or else the authenticated
/// principal of the HTTP request. Malformed claims count as absent (fail closed); a scope with neither is anonymous.
/// </summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor, ScopePrincipal scopePrincipal) : ICurrentUser
{
    private ClaimsPrincipal? User =>
        (scopePrincipal.Principal ?? httpContextAccessor.HttpContext?.User) is { Identity.IsAuthenticated: true } user ? user : null;

    public UserId? UserId => ReadId(AuthClaimTypes.Subject) is { } id ? new UserId(id) : null;

    public Guid? SessionId => ReadId(AuthClaimTypes.Session);

    public bool IsPlatformAdmin => User?.FindAll(AuthClaimTypes.PlatformAdmin).ToList() is [{ Value: "true" }];

    private Guid? ReadId(string claimType)
    {
        var claims = User?.FindAll(claimType).ToList();
        return claims is [var claim] && Guid.TryParse(claim.Value, out var id) && id != Guid.Empty ? id : null;
    }
}
