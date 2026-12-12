using HospitalityOS.BuildingBlocks.Infrastructure.Security;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Identity.Domain.Sessions;
using HospitalityOS.Modules.Identity.Domain.Users;
using HospitalityOS.Modules.Identity.Infrastructure;
using HospitalityOS.Modules.Identity.Infrastructure.Tokens;
using Microsoft.Extensions.Options;

namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>Issues the tokens of a session: the next refresh token (stored hashed) and an access token for its context.</summary>
internal sealed class SessionIssuer(IdentityDbContext db, AccessTokenIssuer accessTokens, IOptions<JwtOptions> options, IClock clock)
{
    /// <summary>Adds the session's next refresh token to the unit of work and returns everything the client receives.</summary>
    public SignedIn Continue(User user, UserSession session, UserAccess access)
    {
        var (refreshToken, value) = RefreshToken.Issue(session, options.Value.RefreshTokenLifetime, clock);
        db.RefreshTokens.Add(refreshToken);
        return new SignedIn(Describe(user, session, access), value, refreshToken.ExpiresAt);
    }

    /// <summary>A new access token for the session's current context, without touching the refresh token.</summary>
    public SessionResponse Describe(User user, UserSession session, UserAccess access)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(access);

        var token = accessTokens.Issue(user, session);
        return new SessionResponse(
            token.Token,
            token.ExpiresAt,
            new SessionUser(user.Id.Value, user.Email, user.DisplayName, user.Locale, user.IsPlatformAdmin),
            session.SelectedTenantId?.Value,
            session.SelectedPropertyId?.Value,
            access.Describe());
    }
}
