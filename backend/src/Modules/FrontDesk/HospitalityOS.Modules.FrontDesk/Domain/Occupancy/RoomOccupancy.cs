using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.FrontDesk.Domain.Occupancy;

/// <summary>Occupancy of a room — dimension 1 of the room status (ADR-0005), owned by FrontDesk.</summary>
internal enum OccupancyState
{
    Vacant,
    Occupied,
}

/// <summary>
/// The occupancy dimension of one room (entities.md: RoomOccupancy). A room without a row is vacant. An occupied room
/// belongs to exactly one in-house stay.
/// </summary>
internal sealed class RoomOccupancy
{
    private RoomOccupancy()
    {
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public RoomId RoomId { get; private set; }

    public OccupancyState State { get; private set; }

    public Guid? StayId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static RoomOccupancy Vacant(TenantId tenantId, PropertyId propertyId, RoomId roomId, DateTimeOffset now) =>
        new() { TenantId = tenantId, PropertyId = propertyId, RoomId = roomId, State = OccupancyState.Vacant, UpdatedAt = now };

    public void Occupy(Guid stayId, DateTimeOffset now)
    {
        if (State == OccupancyState.Occupied && StayId != stayId)
        {
            throw new InvalidOperationException("The room is occupied by another stay.");
        }

        State = OccupancyState.Occupied;
        StayId = stayId;
        UpdatedAt = now;
    }

    public void Vacate(DateTimeOffset now)
    {
        State = OccupancyState.Vacant;
        StayId = null;
        UpdatedAt = now;
    }
}
