using HospitalityOS.BuildingBlocks.Infrastructure.Security;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Identity.Domain.Sessions;
using HospitalityOS.Modules.Identity.Domain.Users;
using HospitalityOS.Modules.Identity.Infrastructure;
using HospitalityOS.Modules.Identity.Infrastructure.Tokens;
using HospitalityOS.Modules.Platform.Contracts;
using Microsoft.Extensions.Options;

namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>Issues the tokens of a session: the next refresh token (stored hashed) and an access token for its context.</summary>
internal sealed class SessionIssuer(
    IdentityDbContext db,
    AccessTokenIssuer accessTokens,
    ITenantDirectory directory,
    IOptions<JwtOptions> options,
    IClock clock)
{
    /// <summary>Adds the session's next refresh token to the unit of work and returns everything the client receives.</summary>
    public async Task<SignedIn> ContinueAsync(User user, UserSession session, UserAccess access, CancellationToken cancellationToken)
    {
        var (refreshToken, value) = RefreshToken.Issue(session, options.Value.RefreshTokenLifetime, clock);
        db.RefreshTokens.Add(refreshToken);
        return new SignedIn(await DescribeAsync(user, session, access, cancellationToken), value, refreshToken.ExpiresAt);
    }

    /// <summary>
    /// A new access token for the session's current context, without touching the refresh token. Needs the verified
    /// tenant-less unit of work (<c>ActAsUserAsync</c>): the names come from <see cref="ITenantDirectory"/>.
    /// </summary>
    public async Task<SessionResponse> DescribeAsync(User user, UserSession session, UserAccess access, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(access);

        var tenants = await directory.DescribeAsync(
            access.ActiveTenants, access.OrganizationTenants(), access.AssignedProperties(), cancellationToken);
        var token = accessTokens.Issue(user, session);
        return new SessionResponse(
            token.Token,
            token.ExpiresAt,
            new SessionUser(user.Id.Value, user.Email, user.DisplayName, user.Locale, user.IsPlatformAdmin),
            session.SelectedTenantId?.Value,
            session.SelectedPropertyId?.Value,
            access.Describe(),
            [
                .. tenants.Select(tenant => new SessionTenant(
                    tenant.Id.Value,
                    tenant.Name,
                    [.. tenant.Properties.Select(property => new SessionProperty(property.Id.Value, property.Name))],
                    tenant.AccentLight is { } light ? new SessionAccent(light, tenant.AccentDark) : null)),
            ]);
    }
}
