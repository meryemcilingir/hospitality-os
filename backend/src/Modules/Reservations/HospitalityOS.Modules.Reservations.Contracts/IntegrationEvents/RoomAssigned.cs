using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary><c>reservations.room-assigned</c> v1 (domain-events.md): a room is held for a line over <c>[From, To)</c>. Consumers: Insights (board flags), Housekeeping.</summary>
public sealed record RoomAssigned(Guid ReservationId, Guid LineId, Guid RoomId, DateOnly From, DateOnly To, bool IsTypeChange) : IIntegrationEvent
{
    public static string EventType => "reservations.room-assigned";

    public static int SchemaVersion => 1;
}
