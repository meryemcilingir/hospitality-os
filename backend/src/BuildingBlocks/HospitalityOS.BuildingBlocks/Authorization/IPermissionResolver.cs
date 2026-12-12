namespace HospitalityOS.BuildingBlocks.Authorization;

/// <summary>
/// The effective permissions of the current user in the current tenant and property, resolved server-side on every
/// request (permissions are not embedded in the token, security-and-authorization.md §1). Implemented by Identity.
/// </summary>
public interface IPermissionResolver
{
    /// <summary>
    /// Platform permissions when the caller is a platform administrator, plus the union of the permissions of the
    /// caller's role assignments that cover the active tenant (organisation scope) or the active property (property
    /// scope). Empty for anonymous callers. Resolved at most once per scope.
    /// </summary>
    Task<IReadOnlySet<string>> GetPermissionsAsync(CancellationToken cancellationToken);
}
