using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Identity.Domain.Sessions;
using HospitalityOS.Modules.Identity.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Identity.Features.Logout;

/// <summary>
/// Ends the session identified by the refresh cookie or, without a cookie, by the access token's <c>sid</c>.
/// Idempotent: an unknown or already ended session is a success. Access tokens already issued expire on their own
/// (15 minutes). Tenant-less (ADR-0013).
/// </summary>
internal sealed record Logout(string? RefreshToken) : ICommand<Result>, ITenantlessRequest
{
    public override string ToString() => "Logout { RefreshToken = *** }";
}

internal sealed class LogoutHandler(IdentityDbContext db, ICurrentUser currentUser, IClock clock) : ICommandHandler<Logout, Result>
{
    public async Task<Result> HandleAsync(Logout request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? sessionId = null;
        if (request.RefreshToken is { } refreshToken)
        {
            var hash = RefreshToken.Hash(refreshToken);
            sessionId = await db.RefreshTokens
                .Where(token => token.TokenHash == hash)
                .Select(token => (Guid?)token.SessionId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        if (sessionId is null && currentUser is { UserId: not null, SessionId: { } tokenSessionId })
        {
            sessionId = tokenSessionId;
        }

        var userSession = sessionId is null
            ? null
            : await db.Sessions.SingleOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken);

        // With only an access token, the session must belong to its subject.
        if (userSession is not null && (request.RefreshToken is not null || userSession.UserId == currentUser.UserId))
        {
            userSession.Revoke(SessionRevocationReasons.Logout, clock.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
