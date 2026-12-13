using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.PropertySetup.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Features.Inventory;

namespace HospitalityOS.Modules.Reservations.Consumers;

/// <summary>
/// The property's structure changed (task 1.3): a room type was created, changed or deleted. Re-syncs the property's
/// inventory — creates the new type's 730 rows, removes empty rows of a deleted type. Idempotent (inbox + set-based SQL).
/// </summary>
internal sealed class RoomTypeChangedConsumer(InventorySync sync) : IIntegrationEventHandler<RoomTypeChanged>
{
    public async Task HandleAsync(RoomTypeChanged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is { } propertyId)
        {
            await sync.SyncAsync(propertyId, cancellationToken);
        }
    }
}

/// <summary>
/// A room was created, deactivated, reactivated or moved to another type: the physical count follows (task 1.3); a
/// reduction below what is sold raises <c>reservations.inventory-conflict-detected</c> (M1 analogy: reality wins).
/// </summary>
internal sealed class RoomChangedConsumer(InventorySync sync) : IIntegrationEventHandler<RoomChanged>
{
    public async Task HandleAsync(RoomChanged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is { } propertyId)
        {
            await sync.SyncAsync(propertyId, cancellationToken);
        }
    }
}

/// <summary>
/// The property was configured (or its time zone changed): until then no "today" exists, so this is when the inventory
/// of already created room types is first generated.
/// </summary>
internal sealed class PropertySettingsChangedConsumer(InventorySync sync) : IIntegrationEventHandler<PropertySettingsChanged>
{
    public async Task HandleAsync(PropertySettingsChanged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is { } propertyId)
        {
            await sync.SyncAsync(propertyId, cancellationToken);
        }
    }
}
