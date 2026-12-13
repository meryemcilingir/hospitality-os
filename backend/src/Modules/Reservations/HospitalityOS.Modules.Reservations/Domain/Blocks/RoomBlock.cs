using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Reservations.Domain.Blocks;

internal enum RoomBlockKind
{
    OutOfOrder,
    OutOfService,
}

/// <summary>
/// Reservations' local copy of a Maintenance period (from <c>maintenance.room-operational-status-changed</c>; Reservations
/// may not call Maintenance): the nights <c>[From, To)</c> (<c>To</c> null = open-ended OOS) in which the room takes no
/// new assignment (M3) and existing ones are conflicts (M2). <c>RoomTypeId</c> is the type whose inventory an OOO period
/// reduced (M1), kept so the return (M5) gives the nights back to the same rows.
/// </summary>
internal sealed class RoomBlock
{
    private RoomBlock()
    {
    }

    public Guid PeriodId { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public RoomId RoomId { get; private set; }

    public RoomTypeId RoomTypeId { get; private set; }

    public RoomBlockKind Kind { get; private set; }

    public DateOnly From { get; private set; }

    public DateOnly? To { get; private set; }

    public static RoomBlock Create(TenantId tenantId, PropertyId propertyId, Guid periodId, RoomId roomId, RoomTypeId roomTypeId, RoomBlockKind kind, DateOnly from, DateOnly? to) =>
        new() { TenantId = tenantId, PropertyId = propertyId, PeriodId = periodId, RoomId = roomId, RoomTypeId = roomTypeId, Kind = kind, From = from, To = to };

    /// <summary>M5: the block ends at <paramref name="date"/> (never later than it was).</summary>
    public void EndAt(DateOnly date) => To = To is { } end && end < date ? end : (date < From ? From : date);
}
