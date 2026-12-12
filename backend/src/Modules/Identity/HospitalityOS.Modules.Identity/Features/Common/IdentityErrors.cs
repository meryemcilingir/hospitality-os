using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>Expected failures of the sign-in flow. Messages never say which part of a credential was wrong.</summary>
internal static class IdentityErrors
{
    /// <summary>Unknown e-mail, wrong password, disabled or locked-out user: one answer, so accounts cannot be probed.</summary>
    public static readonly Error InvalidCredentials = Error.Unauthorized("auth.invalid_credentials", "The e-mail or password is incorrect.");

    public static readonly Error NoActiveMembership = Error.Forbidden(
        "auth.no_active_membership",
        "Your account is not an active member of any organisation.");

    public static readonly Error InvalidRefreshToken = Error.Unauthorized("auth.invalid_refresh_token", "The session has expired. Please sign in again.");

    public static readonly Error RefreshTokenReused = Error.Unauthorized(
        "auth.refresh_token_reused",
        "This session was ended for your security. Please sign in again.");

    public static readonly Error SessionInvalid = Error.Unauthorized("auth.session_invalid", "The session has ended. Please sign in again.");

    public static readonly Error NotAMember = Error.Forbidden("auth.not_a_member", "You are not an active member of this organisation.");

    public static readonly Error PropertyNotAssigned = Error.Forbidden(
        "auth.property_not_assigned",
        "You have no role for this property.");
}
