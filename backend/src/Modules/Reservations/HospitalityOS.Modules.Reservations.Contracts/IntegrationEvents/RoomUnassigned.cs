using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary>
/// <c>reservations.room-unassigned</c> v1 (domain-events.md, task 2.5): a line's room segment over <c>[From, To)</c> was
/// cancelled — unassignment, reassignment, a modification that no longer fits, cancellation or no-show. A segment that
/// is rescheduled publishes <c>room-assigned</c> with its new dates instead. Consumers: Insights (arrival flags),
/// Housekeeping (arrival priority, 2.2).
/// </summary>
public sealed record RoomUnassigned(Guid ReservationId, Guid LineId, Guid RoomId, DateOnly From, DateOnly To) : IIntegrationEvent
{
    public static string EventType => "reservations.room-unassigned";

    public static int SchemaVersion => 1;
}
