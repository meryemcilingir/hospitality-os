using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Housekeeping.Domain;

/// <summary>
/// Housekeeping's local copy of a reservation line's room before check-in (from <c>reservations.room-assigned</c> /
/// <c>room-unassigned</c>): which rooms expect a guest today and when (task 2.2, H5 v0.1 "arrival today" with ETA).
/// Housekeeping may not call Reservations. Check-in leaves a tombstone (<see cref="CheckedIn"/>) instead of deleting the
/// row: FrontDesk's and Reservations' outboxes are processed independently, so the line's <c>room-assigned</c> may arrive
/// after its <c>stay-checked-in</c> and must not bring the arrival back.
/// </summary>
internal sealed class ExpectedArrival
{
    private ExpectedArrival()
    {
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public Guid LineId { get; private set; }

    public RoomId RoomId { get; private set; }

    public DateOnly From { get; private set; }

    public DateOnly To { get; private set; }

    /// <summary>The booker's ETA in the property's local time, null when unknown.</summary>
    public TimeOnly? ExpectedArrivalTime { get; private set; }

    /// <summary>The line's guest has checked in: no longer an arrival, whatever room events still come.</summary>
    public bool CheckedIn { get; private set; }

    public static ExpectedArrival Create(TenantId tenantId, PropertyId propertyId, Guid lineId) =>
        new() { TenantId = tenantId, PropertyId = propertyId, LineId = lineId };

    public void MarkCheckedIn(RoomId roomId, DateOnly from)
    {
        CheckedIn = true;
        if (RoomId == default)
        {
            RoomId = roomId;
            From = from;
            To = from;
        }
    }

    public void Hold(RoomId roomId, DateOnly from, DateOnly to, TimeOnly? expectedArrivalTime)
    {
        RoomId = roomId;
        From = from;
        To = to;
        ExpectedArrivalTime = expectedArrivalTime;
    }
}

/// <summary>
/// Housekeeping's local copy of FrontDesk's business date (from <c>frontdesk.business-date-advanced</c>): which arrivals
/// are "today". Only forward (F8).
/// </summary>
internal sealed class HousekeepingBusinessDate
{
    private HousekeepingBusinessDate()
    {
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public DateOnly Date { get; private set; }

    public static HousekeepingBusinessDate Create(TenantId tenantId, PropertyId propertyId, DateOnly date) =>
        new() { TenantId = tenantId, PropertyId = propertyId, Date = date };

    public void MoveTo(DateOnly date)
    {
        if (date > Date)
        {
            Date = date;
        }
    }
}
