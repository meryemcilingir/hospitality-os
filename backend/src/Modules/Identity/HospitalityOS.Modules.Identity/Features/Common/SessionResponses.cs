namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>
/// What the client learns after login, refresh or property selection: the access token, the user, the selected
/// tenant/property, every role assignment in tenants with an active membership, and the names of the tenants and
/// properties the user may select (for the property picker, ADR-0013 §9). Permissions are not included: they are resolved
/// per request (<c>GET /api/me/permissions</c>).
/// </summary>
internal sealed record SessionResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    SessionUser User,
    Guid? TenantId,
    Guid? PropertyId,
    IReadOnlyList<SessionRoleAssignment> RoleAssignments,
    IReadOnlyList<SessionTenant> Tenants);

internal sealed record SessionUser(Guid Id, string Email, string DisplayName, string Locale, bool IsPlatformAdmin);

internal sealed record SessionRoleAssignment(Guid TenantId, string RoleCode, string ScopeType, Guid ScopeId);

/// <summary>
/// A tenant the user may select (active membership, active tenant) and its selectable active properties: all of them
/// with an organisation-level role, else those of the user's property-level roles. <see cref="Accent"/> is the tenant's
/// accent colour (task 2.9); the client checks its contrast before applying it.
/// </summary>
internal sealed record SessionTenant(Guid Id, string Name, IReadOnlyList<SessionProperty> Properties, SessionAccent? Accent);

/// <summary>A tenant's accent colour, <c>#RRGGBB</c>, for the light theme and optionally the dark theme.</summary>
internal sealed record SessionAccent(string Light, string? Dark);

internal sealed record SessionProperty(Guid Id, string Name);

/// <summary>A started or continued session: the response plus the refresh token for the cookie (never in the body).</summary>
internal sealed record SignedIn(SessionResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
