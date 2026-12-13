using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts;

namespace HospitalityOS.Modules.Reservations.Domain.Assignments;

/// <summary>State of an assignment segment.</summary>
internal enum AssignmentStatus
{
    /// <summary>The room is held for the period; only active segments take part in R6.</summary>
    Active,

    /// <summary>The guest left the room (room move from that date, check-out) — the segment is history.</summary>
    Ended,

    /// <summary>Never used: unassigned, reassigned before arrival, cancelled reservation.</summary>
    Cancelled,
}

/// <summary>
/// A physical room for a reservation line over <c>[From, To)</c> (entities.md). R6: two active assignments never overlap
/// for the same room — checked by the feature first, guarded by the database's <c>EXCLUDE</c> constraint. R7: the room's
/// type equals the line's type unless the change is explicitly recorded (<see cref="IsTypeChange"/>); inventory stays
/// counted on the booked type.
/// </summary>
internal sealed class RoomAssignment
{
    private RoomAssignment()
    {
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public ReservationId ReservationId { get; private set; }

    public Guid LineId { get; private set; }

    public RoomId RoomId { get; private set; }

    /// <summary>The room's type when assigned (differs from the line's type only for a recorded upgrade/downgrade, R7).</summary>
    public RoomTypeId RoomTypeId { get; private set; }

    public bool IsTypeChange { get; private set; }

    public DateOnly From { get; private set; }

    /// <summary>Exclusive end (the departure date of the segment).</summary>
    public DateOnly To { get; private set; }

    public AssignmentStatus Status { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public UserId? AssignedBy { get; private set; }

    public static RoomAssignment Create(
        TenantId tenantId,
        PropertyId propertyId,
        ReservationId reservationId,
        Guid lineId,
        RoomId roomId,
        RoomTypeId roomTypeId,
        bool isTypeChange,
        DateOnly from,
        DateOnly to,
        UserId? assignedBy,
        DateTimeOffset now)
    {
        if (to <= from)
        {
            throw new ArgumentException("An assignment covers at least one night.", nameof(to));
        }

        return new RoomAssignment
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            PropertyId = propertyId,
            ReservationId = reservationId,
            LineId = lineId,
            RoomId = roomId,
            RoomTypeId = roomTypeId,
            IsTypeChange = isTypeChange,
            From = from,
            To = to,
            Status = AssignmentStatus.Active,
            AssignedAt = now,
            AssignedBy = assignedBy,
        };
    }

    public bool Overlaps(DateOnly from, DateOnly to) => From < to && from < To;

    public void Cancel()
    {
        if (Status == AssignmentStatus.Active)
        {
            Status = AssignmentStatus.Cancelled;
        }
    }

    /// <summary>The guest leaves the room on <paramref name="date"/> (room move, early check-out): the segment ends there.</summary>
    public void EndOn(DateOnly date)
    {
        if (date <= From)
        {
            Status = AssignmentStatus.Cancelled;
            return;
        }

        To = date < To ? date : To;
        Status = AssignmentStatus.Ended;
    }

    /// <summary>The reservation's dates changed before arrival (R5): the same room for the new period.</summary>
    public void Reschedule(DateOnly from, DateOnly to)
    {
        if (to <= from)
        {
            throw new ArgumentException("An assignment covers at least one night.", nameof(to));
        }

        From = from;
        To = to;
    }

    /// <summary>The stay now ends on <paramref name="to"/> (extension, F4).</summary>
    public void ExtendTo(DateOnly to)
    {
        if (to <= From)
        {
            throw new ArgumentException("An assignment covers at least one night.", nameof(to));
        }

        To = to;
    }
}
