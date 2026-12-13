using HospitalityOS.Modules.FrontDesk.Domain.Stays;

namespace HospitalityOS.Modules.FrontDesk.Features.Stays;

/// <summary>A stay; <c>version</c> is its row version.</summary>
internal sealed record StayResponse(
    Guid Id,
    Guid ReservationId,
    Guid LineId,
    Guid RoomId,
    string? RoomNumber,
    StayStatus Status,
    DateOnly Arrival,
    DateOnly ExpectedDeparture,
    DateTimeOffset CheckedInAt,
    DateTimeOffset? CheckedOutAt,
    bool IsWalkIn,
    uint Version)
{
    public static StayResponse From(Stay stay, string? roomNumber)
    {
        ArgumentNullException.ThrowIfNull(stay);
        return new(
            stay.Id, stay.ReservationId.Value, stay.LineId, stay.CurrentRoomId.Value, roomNumber, stay.Status, stay.Arrival, stay.ExpectedDeparture,
            stay.CheckedInAt, stay.CheckedOutAt, stay.IsWalkIn, stay.RowVersion);
    }
}
