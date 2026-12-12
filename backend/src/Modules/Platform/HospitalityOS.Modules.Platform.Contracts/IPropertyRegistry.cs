using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Platform.Contracts;

/// <summary>
/// Synchronous query of the property registry for other modules (modules.md §3: Identity → Platform). Runs inside the
/// caller's unit of work and tenant context, so it only ever sees properties of the current tenant.
/// </summary>
public interface IPropertyRegistry
{
    /// <summary>The property exists in the current tenant and is active.</summary>
    Task<bool> IsActivePropertyAsync(PropertyId propertyId, CancellationToken cancellationToken);
}
