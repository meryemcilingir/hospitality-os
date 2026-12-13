using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Reservations.Contracts;

/// <summary>
/// Reservations for FrontDesk (modules.md §3: FrontDesk → Reservations). Queries, plus the Reservations part of the
/// atomic stay operations of ADR-0016 — those enlist in the caller's unit of work, so a failure of either module rolls
/// back both. The FrontDesk business date is always a parameter: Reservations never derives it for these operations.
/// </summary>
public interface IReservationsApi
{
    /// <summary>A line of a reservation of the current property, or <see langword="null"/>.</summary>
    Task<ReservationLineInfo?> GetLineAsync(ReservationId reservationId, Guid lineId, CancellationToken cancellationToken);

    /// <summary>
    /// ADR-0016 <c>CheckIn</c>, Reservations part (F1, F2): the reservation is confirmed (or already in house for another
    /// line), arrives on <paramref name="businessDate"/>, and the line has an active room assignment for that night; the
    /// reservation becomes <c>InHouse</c>. Failures: <c>reservations.not_found</c>, <c>line_not_found</c>,
    /// <c>not_confirmed</c>, <c>arrival_not_today</c>, <c>no_room_assigned</c>.
    /// </summary>
    Task<Result<CheckInInfo>> CheckInAsync(ReservationId reservationId, Guid lineId, DateOnly businessDate, CancellationToken cancellationToken);
}

/// <summary>A reservation line as FrontDesk sees it; <c>RoomId</c> is the room assigned for the arrival night, if any.</summary>
public sealed record ReservationLineInfo(
    ReservationId ReservationId,
    Guid LineId,
    string ConfirmationNumber,
    string Status,
    DateOnly Arrival,
    DateOnly Departure,
    RoomTypeId RoomTypeId,
    RoomId? RoomId,
    bool Vip);

/// <summary>What a check-in needs from the reservation: the assigned room and the stay's dates.</summary>
public sealed record CheckInInfo(RoomId RoomId, DateOnly Arrival, DateOnly Departure, bool Vip);
