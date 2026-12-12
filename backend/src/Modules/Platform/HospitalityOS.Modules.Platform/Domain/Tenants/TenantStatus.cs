namespace HospitalityOS.Modules.Platform.Domain.Tenants;

/// <summary>Lifecycle of a tenant (docs/01-architecture/multi-tenancy.md §8). Suspension arrives with v1.0.</summary>
internal enum TenantStatus
{
    Active,
    Suspended,
}
