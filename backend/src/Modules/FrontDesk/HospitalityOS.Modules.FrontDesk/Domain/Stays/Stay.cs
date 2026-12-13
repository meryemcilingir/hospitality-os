using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;

namespace HospitalityOS.Modules.FrontDesk.Domain.Stays;

/// <summary>State of a stay.</summary>
internal enum StayStatus
{
    InHouse,
    CheckedOut,
}

/// <summary>
/// Physical presence of a guest party in a room (entities.md, FrontDesk): one stay per reservation line. Created by
/// check-in (F2) or walk-in (F3) together with the reservation's <c>InHouse</c> status (ADR-0016).
/// </summary>
internal sealed class Stay
{
    private Stay()
    {
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public ReservationId ReservationId { get; private set; }

    public Guid LineId { get; private set; }

    public RoomId CurrentRoomId { get; private set; }

    public StayStatus Status { get; private set; }

    /// <summary>The business date of the check-in.</summary>
    public DateOnly Arrival { get; private set; }

    public DateOnly ExpectedDeparture { get; private set; }

    public DateTimeOffset CheckedInAt { get; private set; }

    public UserId? CheckedInBy { get; private set; }

    public DateTimeOffset? CheckedOutAt { get; private set; }

    public DateOnly? DepartedOn { get; private set; }

    public bool IsWalkIn { get; private set; }

    public bool Vip { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c>: two desks changing the same stay.</summary>
    public uint RowVersion { get; private set; }

    public bool IsInHouse => Status == StayStatus.InHouse;

    public static Stay CheckIn(
        TenantId tenantId,
        PropertyId propertyId,
        ReservationId reservationId,
        Guid lineId,
        RoomId roomId,
        DateOnly businessDate,
        DateOnly expectedDeparture,
        bool isWalkIn,
        bool vip,
        UserId? by,
        DateTimeOffset now)
    {
        if (expectedDeparture <= businessDate)
        {
            throw new ArgumentException("A stay ends after the day it starts.", nameof(expectedDeparture));
        }

        return new Stay
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            PropertyId = propertyId,
            ReservationId = reservationId,
            LineId = lineId,
            CurrentRoomId = roomId,
            Status = StayStatus.InHouse,
            Arrival = businessDate,
            ExpectedDeparture = expectedDeparture,
            CheckedInAt = now,
            CheckedInBy = by,
            IsWalkIn = isWalkIn,
            Vip = vip,
        };
    }

    /// <summary>F4: the stay now ends later.</summary>
    public void ExtendTo(DateOnly departure)
    {
        EnsureInHouse();
        if (departure <= ExpectedDeparture)
        {
            throw new ArgumentException("An extension ends later.", nameof(departure));
        }

        ExpectedDeparture = departure;
    }

    /// <summary>F5: the guest now sleeps in <paramref name="roomId"/>.</summary>
    public void MoveTo(RoomId roomId)
    {
        EnsureInHouse();
        CurrentRoomId = roomId;
    }

    /// <summary>F6: the guest leaves on <paramref name="businessDate"/>; returns whether that is before the expected departure (F7).</summary>
    public bool CheckOut(DateOnly businessDate, DateTimeOffset now)
    {
        EnsureInHouse();
        Status = StayStatus.CheckedOut;
        CheckedOutAt = now;
        DepartedOn = businessDate;
        return businessDate < ExpectedDeparture;
    }

    private void EnsureInHouse()
    {
        if (Status != StayStatus.InHouse)
        {
            throw new InvalidOperationException("The stay is not in house.");
        }
    }
}
