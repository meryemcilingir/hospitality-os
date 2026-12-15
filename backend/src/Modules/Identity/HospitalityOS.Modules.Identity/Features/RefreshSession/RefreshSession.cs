using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Identity.Domain.Sessions;
using HospitalityOS.Modules.Identity.Features.Common;
using HospitalityOS.Modules.Identity.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.Modules.Identity.Features.RefreshSession;

/// <summary>
/// Rotates the refresh token: the presented token is consumed and the next one issued, with a new access token for the
/// session's selected tenant/property. Reuse of a consumed token revokes the whole session. Tenant-less (ADR-0013).
/// </summary>
internal sealed record RefreshSession(string RefreshToken) : ICommand<Result<SessionOutcome<SignedIn>>>, ITenantlessRequest
{
    public override string ToString() => "RefreshSession { RefreshToken = *** }";
}

internal sealed partial class RefreshSessionHandler(
    IdentityDbContext db,
    DbSession session,
    SessionIssuer issuer,
    ISecurityEventLog securityEvents,
    IClock clock,
    ILogger<RefreshSessionHandler> logger)
    : ICommandHandler<RefreshSession, Result<SessionOutcome<SignedIn>>>
{
    public async Task<Result<SessionOutcome<SignedIn>>> HandleAsync(RefreshSession request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.UtcNow;
        var hash = Domain.Sessions.RefreshToken.Hash(request.RefreshToken);

        var token = await db.RefreshTokens.SingleOrDefaultAsync(candidate => candidate.TokenHash == hash, cancellationToken);
        var userSession = token is null
            ? null
            : await db.Sessions.SingleOrDefaultAsync(candidate => candidate.Id == token.SessionId, cancellationToken);
        if (token is null || userSession is null || !userSession.IsActive || token.IsExpired(now))
        {
            return SessionOutcome<SignedIn>.Rejected(IdentityErrors.InvalidRefreshToken);
        }

        // Consume atomically: of two requests presenting the same token, exactly one wins; the other waits for the
        // row lock, then matches no row and is treated as reuse, like any later replay.
        var consumed = token.UsedAt is null && await db.RefreshTokens
            .Where(candidate => candidate.Id == token.Id && candidate.UsedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.UsedAt, now), cancellationToken) == 1;
        if (!consumed)
        {
            userSession.Revoke(SessionRevocationReasons.RefreshTokenReused, now);
            await db.SaveChangesAsync(cancellationToken);
            LogReuse(logger, userSession.Id, userSession.UserId.Value);
            await securityEvents.RecordAsync(
                new SecurityEvent(SecurityEventKinds.RefreshTokenReused, userSession.UserId.Value, userSession.SelectedTenantId?.Value, "session_revoked"), cancellationToken);
            return SessionOutcome<SignedIn>.Rejected(IdentityErrors.RefreshTokenReused);
        }

        var user = await db.Users.SingleAsync(candidate => candidate.Id == userSession.UserId, cancellationToken);
        if (!user.IsActive)
        {
            userSession.Revoke(SessionRevocationReasons.UserDisabled, now);
            await db.SaveChangesAsync(cancellationToken);
            return SessionOutcome<SignedIn>.Rejected(IdentityErrors.InvalidRefreshToken);
        }

        await session.ActAsUserAsync(user.Id, cancellationToken);
        var access = await UserAccess.LoadAsync(db, user.Id, cancellationToken);

        // Membership or role removed since the last token: fall back to a context the user still has.
        if (userSession.SelectedTenantId is { } tenant && !access.Allows(tenant, userSession.SelectedPropertyId))
        {
            userSession.Select(access.Allows(tenant, null) ? tenant : null, null);
        }

        var signedIn = await issuer.ContinueAsync(user, userSession, access, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return SessionOutcome<SignedIn>.Accepted(signedIn);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected: session {SessionId} of user {UserId} revoked")]
    private static partial void LogReuse(ILogger logger, Guid sessionId, Guid userId);
}
