using FluentValidation;
using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Identity.Domain.Sessions;
using HospitalityOS.Modules.Identity.Domain.Users;
using HospitalityOS.Modules.Identity.Features.Common;
using HospitalityOS.Modules.Identity.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.Modules.Identity.Features.Login;

/// <summary>Signs a staff user in with e-mail and password and starts a session. Tenant-less (ADR-0013).</summary>
internal sealed record Login(string Email, string Password) : ICommand<Result<SessionOutcome<SignedIn>>>, ITenantlessRequest
{
    public const int PasswordMaxLength = 1024;

    // Records print every property; the password must never end up in a log or an exception message.
    public override string ToString() => "Login { Email = ***, Password = *** }";
}

internal sealed class LoginValidator : AbstractValidator<Login>
{
    public LoginValidator()
    {
        RuleFor(login => login.Email).NotEmpty().MaximumLength(User.EmailMaxLength);
        RuleFor(login => login.Password).NotEmpty().MaximumLength(Login.PasswordMaxLength);
    }
}

internal sealed partial class LoginHandler(
    IdentityDbContext db,
    DbSession session,
    IPasswordHasher<User> passwordHasher,
    SessionIssuer issuer,
    ISecurityEventLog securityEvents,
    IClock clock,
    ILogger<LoginHandler> logger)
    : ICommandHandler<Login, Result<SessionOutcome<SignedIn>>>
{
    // Unknown e-mails still pay for one hash verification, so response times do not reveal which accounts exist.
    private static readonly Lazy<string> _dummyHash = new(() => new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString()));

    public async Task<Result<SessionOutcome<SignedIn>>> HandleAsync(Login request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.UtcNow;
        var normalizedEmail = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(candidate => candidate.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null || user.PasswordHash is null)
        {
            passwordHasher.VerifyHashedPassword(null!, _dummyHash.Value, request.Password);
            // No e-mail is stored for an unknown account (personal data); the IP and time are enough to spot an attack.
            await FailedAsync(user is null ? null : user.Id.Value, user is null ? "unknown_account" : "no_password", cancellationToken);
            return SessionOutcome<SignedIn>.Rejected(IdentityErrors.InvalidCredentials);
        }

        if (!user.IsActive || user.IsLockedOut(now))
        {
            // Like ASP.NET Core Identity: a locked-out user is not even checked, and the attempt does not extend the lockout.
            LogRejected(logger, user.Id.Value, user.IsActive ? "locked_out" : "disabled");
            await FailedAsync(user.Id.Value, user.IsActive ? "locked_out" : "disabled", cancellationToken);
            return SessionOutcome<SignedIn>.Rejected(IdentityErrors.InvalidCredentials);
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            user.RecordFailedLogin(now);
            await db.SaveChangesAsync(cancellationToken);
            var reason = user.IsLockedOut(now) ? "wrong_password_locked_out" : "wrong_password";
            LogRejected(logger, user.Id.Value, reason);
            await FailedAsync(user.Id.Value, reason, cancellationToken);
            return SessionOutcome<SignedIn>.Rejected(IdentityErrors.InvalidCredentials);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password));
        }

        user.RecordSuccessfulLogin(now);

        // The user is verified: from here RLS shows their own memberships and role assignments (ADR-0013).
        await session.ActAsUserAsync(user.Id, cancellationToken);
        var access = await UserAccess.LoadAsync(db, user.Id, cancellationToken);
        if (access.ActiveTenants.Count == 0 && !user.IsPlatformAdmin)
        {
            await db.SaveChangesAsync(cancellationToken);
            await FailedAsync(user.Id.Value, "no_membership", cancellationToken);
            return SessionOutcome<SignedIn>.Rejected(IdentityErrors.NoActiveMembership);
        }

        var (tenant, property) = access.DefaultSelection();
        var userSession = UserSession.Start(user.Id, tenant, property, clock);
        db.Sessions.Add(userSession);
        var signedIn = await issuer.ContinueAsync(user, userSession, access, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        LogSignedIn(logger, user.Id.Value, userSession.Id);
        await securityEvents.RecordAsync(new SecurityEvent(SecurityEventKinds.LoginSucceeded, user.Id.Value, tenant?.Value), cancellationToken);
        return SessionOutcome<SignedIn>.Accepted(signedIn);
    }

    private Task FailedAsync(Guid? userId, string reason, CancellationToken cancellationToken) =>
        securityEvents.RecordAsync(new SecurityEvent(SecurityEventKinds.LoginFailed, userId, Outcome: reason), cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "Login rejected for user {UserId}: {Reason}")]
    private static partial void LogRejected(ILogger logger, Guid userId, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} signed in, session {SessionId}")]
    private static partial void LogSignedIn(ILogger logger, Guid userId, Guid sessionId);
}
