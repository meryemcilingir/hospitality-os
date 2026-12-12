namespace HospitalityOS.Modules.Identity.Domain.Roles;

/// <summary>What a role assignment covers (security-and-authorization.md §2).</summary>
internal enum RoleScopeType
{
    /// <summary>The whole tenant; the scope id is the tenant id.</summary>
    Organization,

    /// <summary>One property of the tenant; the scope id is the property id.</summary>
    Property,
}
