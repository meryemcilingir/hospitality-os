using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Reservations.Domain.BusinessDates;

/// <summary>
/// Reservations' local copy of FrontDesk's business date, fed by <c>frontdesk.business-date-advanced</c> (it may not call
/// FrontDesk, modules.md §3). Used only for Reservations' own reads and HTTP features (availability, booking, rates);
/// FrontDesk-initiated operations pass the date explicitly (owner decision 2026-12-13). Never moves backward (F8).
/// </summary>
internal sealed class BusinessDateCopy
{
    private BusinessDateCopy()
    {
    }

    public PropertyId PropertyId { get; private set; }

    public TenantId TenantId { get; private set; }

    public DateOnly Date { get; private set; }

    public static BusinessDateCopy Create(TenantId tenantId, PropertyId propertyId, DateOnly date) => new() { TenantId = tenantId, PropertyId = propertyId, Date = date };

    public void MoveTo(DateOnly date)
    {
        if (date > Date)
        {
            Date = date;
        }
    }
}
