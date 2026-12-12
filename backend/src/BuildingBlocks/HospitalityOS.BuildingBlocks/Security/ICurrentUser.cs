namespace HospitalityOS.BuildingBlocks.Security;

/// <summary>
/// The authenticated staff user of the current scope, from the validated access token (<c>sub</c>, <c>sid</c>,
/// <c>platform</c>). Empty for anonymous requests and for scopes without an HTTP request (consumers, jobs).
/// </summary>
/// <remarks>Tenant and property are not here: they are the <see cref="Tenancy.ITenantContext"/>.</remarks>
public interface ICurrentUser
{
    /// <summary>The user, or <see langword="null"/> when the caller is anonymous.</summary>
    UserId? UserId { get; }

    /// <summary>The sign-in session the access token belongs to (<c>sid</c>).</summary>
    Guid? SessionId { get; }

    /// <summary>The token carries the platform administrator claim (role PA, security-and-authorization.md §3).</summary>
    bool IsPlatformAdmin { get; }
}
