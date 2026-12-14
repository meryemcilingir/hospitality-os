using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary>
/// <c>reservations.room-assigned</c> v1 (domain-events.md): a room is held for a line over <c>[From, To)</c>. Consumers:
/// Insights (board flags), Housekeeping (arrival priority). <c>ExpectedArrivalTime</c> (additive, task 2.2): the
/// booker's ETA in the property's local time, null when unknown.
/// </summary>
public sealed record RoomAssigned(
    Guid ReservationId,
    Guid LineId,
    Guid RoomId,
    DateOnly From,
    DateOnly To,
    bool IsTypeChange,
    TimeOnly? ExpectedArrivalTime = null) : IIntegrationEvent
{
    public static string EventType => "reservations.room-assigned";

    public static int SchemaVersion => 1;
}
