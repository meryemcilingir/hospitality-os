using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Billing.Contracts;

/// <summary>
/// Billing for FrontDesk (modules.md §3: FrontDesk → Billing). Only the Billing part of <c>CheckOut</c>, an atomic stay
/// operation (ADR-0016): it enlists in the caller's unit of work, so the folio stays open when the check-out fails and the
/// stay stays in house when closing the folio fails.
/// </summary>
public interface IBillingApi
{
    /// <summary>
    /// F6: closes the stay's folio, which needs balance 0 (<c>billing.balance_not_zero</c>, 422). A stay whose folio was
    /// not opened yet (event still in flight) gets an empty one, closed at once.
    /// </summary>
    Task<Result<ClosedFolioInfo>> CloseFolioForCheckOutAsync(PropertyId propertyId, Guid stayId, CancellationToken cancellationToken);
}

/// <summary>The closed folio: its id and the total charged (after reversals).</summary>
public sealed record ClosedFolioInfo(Guid FolioId, decimal TotalCharges, string Currency);
