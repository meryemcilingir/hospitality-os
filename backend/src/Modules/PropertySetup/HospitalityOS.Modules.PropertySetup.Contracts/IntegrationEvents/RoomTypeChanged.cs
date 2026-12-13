using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.PropertySetup.Contracts.IntegrationEvents;

/// <summary>
/// <c>property.room-type-changed</c> v1: a room type was created, updated or deleted (domain-events.md). Reservations
/// creates and maintains the room type's inventory; Insights updates names.
/// </summary>
public sealed record RoomTypeChanged(Guid RoomTypeId, string Code, string Name, int MaxOccupancy, bool IsDeleted) : IIntegrationEvent
{
    public static string EventType => "property.room-type-changed";

    public static int SchemaVersion => 1;
}
