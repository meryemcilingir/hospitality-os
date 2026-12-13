using HospitalityOS.BuildingBlocks.Results;

namespace HospitalityOS.BuildingBlocks.Tenancy;

/// <summary>Expected failures of the tenant context that feature handlers return as <see cref="Result"/>.</summary>
public static class TenancyErrors
{
    /// <summary>
    /// A property-scoped feature (rooms, rates, reservations) was called without a selected property, e.g. by an
    /// organisation-level owner session. 403, like a missing tenant context at the HTTP edge.
    /// </summary>
    public static readonly Error PropertyContextMissing = Error.Forbidden(
        "tenant.property_context_missing",
        "This action needs a selected property; select one first.");
}
