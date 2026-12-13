using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Billing.Domain;

/// <summary>
/// Billing's local copy of FrontDesk's business date (from <c>frontdesk.business-date-advanced</c>; Billing may not call
/// FrontDesk), the business date of manual postings. Room charges carry their date in the event. Only forward (F8).
/// </summary>
internal sealed class BillingBusinessDate
{
    private BillingBusinessDate()
    {
    }

    public PropertyId PropertyId { get; private set; }

    public TenantId TenantId { get; private set; }

    public DateOnly Date { get; private set; }

    public static BillingBusinessDate Create(TenantId tenantId, PropertyId propertyId, DateOnly date) => new() { TenantId = tenantId, PropertyId = propertyId, Date = date };

    public void MoveTo(DateOnly date)
    {
        if (date > Date)
        {
            Date = date;
        }
    }
}
