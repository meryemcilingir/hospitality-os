using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;

/// <summary>
/// <c>frontdesk.stay-room-moved</c> v1 (domain-events.md, F5). Consumers: Housekeeping (old room → Dirty, task 2.1), Insights.
/// </summary>
public sealed record StayRoomMoved(Guid StayId, Guid FromRoomId, Guid ToRoomId, DateOnly BusinessDate, string Reason) : IIntegrationEvent
{
    public static string EventType => "frontdesk.stay-room-moved";

    public static int SchemaVersion => 1;
}
