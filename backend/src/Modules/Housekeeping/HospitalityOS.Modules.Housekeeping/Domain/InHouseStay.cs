using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Housekeeping.Domain;

/// <summary>
/// Housekeeping's local copy of an in-house stay, kept from FrontDesk's stay events (Housekeeping may not call
/// FrontDesk): the input of the daily stayover tasks and of the VIP bonus. Removed at check-out.
/// </summary>
internal sealed class InHouseStay
{
    private InHouseStay()
    {
    }

    public Guid StayId { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public RoomId RoomId { get; private set; }

    public DateOnly ExpectedDeparture { get; private set; }

    public bool Vip { get; private set; }

    public static InHouseStay Create(TenantId tenantId, PropertyId propertyId, Guid stayId, RoomId roomId, DateOnly expectedDeparture, bool vip) =>
        new() { TenantId = tenantId, PropertyId = propertyId, StayId = stayId, RoomId = roomId, ExpectedDeparture = expectedDeparture, Vip = vip };

    public void MoveTo(RoomId roomId) => RoomId = roomId;

    public void ExtendTo(DateOnly departure) => ExpectedDeparture = departure;
}
