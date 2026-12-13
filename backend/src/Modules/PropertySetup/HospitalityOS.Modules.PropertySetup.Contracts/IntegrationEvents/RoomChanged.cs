using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.PropertySetup.Contracts.IntegrationEvents;

/// <summary>
/// <c>property.room-changed</c> v1: a room was created, updated, deactivated or reactivated (domain-events.md).
/// Reservations recounts the physical inventory (task 1.3); Housekeeping and Insights follow later.
/// </summary>
/// <remarks><c>PreviousRoomTypeId</c>: The room type before this change when it changed, else <see langword="null"/>.</remarks>
public sealed record RoomChanged(
    Guid RoomId,
    string Number,
    Guid RoomTypeId,
    Guid? PreviousRoomTypeId,
    int Floor,
    bool IsActive) : IIntegrationEvent
{
    public static string EventType => "property.room-changed";

    public static int SchemaVersion => 1;
}
