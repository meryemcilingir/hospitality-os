namespace HospitalityOS.BuildingBlocks.Infrastructure.Security;

/// <summary>
/// Claims of the staff access token besides <c>tid</c>/<c>pid</c> (<see cref="Tenancy.TenantClaimTypes"/>). Permissions
/// are never claims; they are resolved server-side (security-and-authorization.md §1).
/// </summary>
public static class AuthClaimTypes
{
    /// <summary>The user id (<c>uuid</c>).</summary>
    public const string Subject = "sub";

    /// <summary>The sign-in session (<c>uuid</c>); a refresh rotates tokens within it, logout revokes it.</summary>
    public const string Session = "sid";

    /// <summary>Present with value <c>true</c> for platform administrators only.</summary>
    public const string PlatformAdmin = "platform";

    /// <summary>Unique token id.</summary>
    public const string TokenId = "jti";
}
