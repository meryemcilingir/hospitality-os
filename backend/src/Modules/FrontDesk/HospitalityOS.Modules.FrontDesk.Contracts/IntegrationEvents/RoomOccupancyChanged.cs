using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;

/// <summary><c>frontdesk.room-occupancy-changed</c> v1: the occupancy dimension of a room (ADR-0005). Consumer: Insights (board).</summary>
public sealed record RoomOccupancyChanged(Guid RoomId, string State, Guid? StayId) : IIntegrationEvent
{
    public const string Occupied = "Occupied";
    public const string Vacant = "Vacant";

    public static string EventType => "frontdesk.room-occupancy-changed";

    public static int SchemaVersion => 1;
}
