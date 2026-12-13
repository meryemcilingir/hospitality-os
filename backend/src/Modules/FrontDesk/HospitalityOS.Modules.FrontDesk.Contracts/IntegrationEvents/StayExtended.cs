using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;

/// <summary><c>frontdesk.stay-extended</c> v1 (domain-events.md): the stay now ends on <c>NewDeparture</c> (F4). Consumers: Housekeeping, Insights.</summary>
public sealed record StayExtended(Guid StayId, Guid RoomId, DateOnly PreviousDeparture, DateOnly NewDeparture) : IIntegrationEvent
{
    public static string EventType => "frontdesk.stay-extended";

    public static int SchemaVersion => 1;
}
