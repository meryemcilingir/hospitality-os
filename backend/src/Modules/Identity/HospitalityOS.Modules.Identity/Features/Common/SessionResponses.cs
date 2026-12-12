namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>
/// What the client learns after login, refresh or property selection: the access token, the user, the selected
/// tenant/property and every role assignment in tenants with an active membership (for the property picker).
/// Permissions are not included: they are resolved per request.
/// </summary>
internal sealed record SessionResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    SessionUser User,
    Guid? TenantId,
    Guid? PropertyId,
    IReadOnlyList<SessionRoleAssignment> RoleAssignments);

internal sealed record SessionUser(Guid Id, string Email, string DisplayName, string Locale, bool IsPlatformAdmin);

internal sealed record SessionRoleAssignment(Guid TenantId, string RoleCode, string ScopeType, Guid ScopeId);

/// <summary>A started or continued session: the response plus the refresh token for the cookie (never in the body).</summary>
internal sealed record SignedIn(SessionResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
