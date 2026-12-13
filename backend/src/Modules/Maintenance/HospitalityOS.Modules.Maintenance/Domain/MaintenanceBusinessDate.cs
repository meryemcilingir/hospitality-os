using HospitalityOS.BuildingBlocks.Tenancy;

namespace HospitalityOS.Modules.Maintenance.Domain;

/// <summary>
/// Maintenance's local copy of FrontDesk's business date (from <c>frontdesk.business-date-advanced</c>; Maintenance may
/// not call FrontDesk): the earliest start of a new period and the date of a return to service. Only forward (F8).
/// </summary>
internal sealed class MaintenanceBusinessDate
{
    private MaintenanceBusinessDate()
    {
    }

    public PropertyId PropertyId { get; private set; }

    public TenantId TenantId { get; private set; }

    public DateOnly Date { get; private set; }

    public static MaintenanceBusinessDate Create(TenantId tenantId, PropertyId propertyId, DateOnly date) => new() { TenantId = tenantId, PropertyId = propertyId, Date = date };

    public void MoveTo(DateOnly date)
    {
        if (date > Date)
        {
            Date = date;
        }
    }
}
