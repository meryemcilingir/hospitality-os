namespace HospitalityOS.BuildingBlocks.Infrastructure.Tenancy;

/// <summary>Claims of the staff access token that carry the tenant (docs/01-architecture/security-and-authorization.md).</summary>
public static class TenantClaimTypes
{
    /// <summary>Tenant id (<c>uuid</c>).</summary>
    public const string TenantId = "tid";

    /// <summary>Active property id (<c>uuid</c>); optional for organisation-level callers.</summary>
    public const string PropertyId = "pid";
}
