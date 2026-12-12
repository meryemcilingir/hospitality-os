using System.Security.Claims;
using System.Text.Encodings.Web;
using HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HospitalityOS.IntegrationTests;

/// <summary>
/// Test-only stand-in for JWT authentication (until task 0.7): authenticates a request that carries
/// <see cref="UserHeader"/> and turns <see cref="TenantHeader"/>/<see cref="PropertyHeader"/> into the same
/// <c>tid</c>/<c>pid</c> claims a real token carries. Header values are passed through unchanged, so tests can send
/// malformed claims too. Requests without <see cref="UserHeader"/> stay anonymous.
/// </summary>
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";
    public const string TenantHeader = "X-Test-Tenant";
    public const string PropertyHeader = "X-Test-Property";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserHeader, out var user))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim> { new("sub", user.ToString()) };
        claims.AddRange(Request.Headers[TenantHeader].Select(value => new Claim(TenantClaimTypes.TenantId, value ?? string.Empty)));
        claims.AddRange(Request.Headers[PropertyHeader].Select(value => new Claim(TenantClaimTypes.PropertyId, value ?? string.Empty)));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
