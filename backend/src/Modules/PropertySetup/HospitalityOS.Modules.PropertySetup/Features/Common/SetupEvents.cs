using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.PropertySetup.Contracts.IntegrationEvents;
using HospitalityOS.Modules.PropertySetup.Domain.Floors;
using HospitalityOS.Modules.PropertySetup.Domain.Rooms;
using HospitalityOS.Modules.PropertySetup.Domain.RoomTypes;

namespace HospitalityOS.Modules.PropertySetup.Features.Common;

/// <summary>Builds and publishes the module's integration events in the command's transaction (E1).</summary>
internal static class SetupEvents
{
    public static Task PublishRoomTypeChangedAsync(this IIntegrationEventPublisher publisher, RoomType roomType, bool deleted, CancellationToken cancellationToken) =>
        publisher.PublishAsync(
            new RoomTypeChanged(roomType.Id.Value, roomType.Code, roomType.Name, roomType.MaxOccupancy, deleted),
            cancellationToken);

    public static Task PublishRoomChangedAsync(
        this IIntegrationEventPublisher publisher,
        Room room,
        Floor floor,
        Contracts.RoomTypeId? previousRoomType,
        CancellationToken cancellationToken) =>
        publisher.PublishAsync(
            new RoomChanged(room.Id.Value, room.Number, room.RoomTypeId.Value, previousRoomType?.Value, floor.Number, room.IsActive),
            cancellationToken);
}
