using System.Globalization;
using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.Modules.Housekeeping.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Maintenance.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Notifications.Domain;
using HospitalityOS.Modules.Notifications.Features;
using HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

namespace HospitalityOS.Modules.Notifications.Consumers;

// Task 2.7: which events notify whom (docs/03-modules/notifications.md §5). Each consumer runs in the event's tenant and
// property context; recipients are resolved there, so a notification never leaves its tenant (T3).

/// <summary>Assignments and claims of cleaning tasks → the assignee ("Room 214 — departure clean assigned to you").</summary>
internal sealed class CleaningTaskAssignedConsumer(Notifier notifier) : IIntegrationEventHandler<CleaningTaskAssigned>
{
    public async Task HandleAsync(CleaningTaskAssigned integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId || context.ActorId == integrationEvent.AssigneeId)
        {
            return; // a housekeeper claiming a task needs no notification about it
        }

        var room = await notifier.RoomNumberAsync(propertyId, integrationEvent.RoomId, cancellationToken);
        await notifier.ToUsersAsync(context, [new UserId(integrationEvent.AssigneeId)], NotificationKinds.TaskAssigned, "info", new() { ["room"] = room }, "/housekeeping/my-tasks", cancellationToken);
    }
}

/// <summary>Work order assignments → the technician.</summary>
internal sealed class WorkOrderAssignedConsumer(Notifier notifier) : IIntegrationEventHandler<WorkOrderAssigned>
{
    public async Task HandleAsync(WorkOrderAssigned integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId || context.ActorId == integrationEvent.AssigneeId)
        {
            return;
        }

        var room = await notifier.RoomNumberAsync(propertyId, integrationEvent.RoomId, cancellationToken);
        await notifier.ToUsersAsync(
            context, [new UserId(integrationEvent.AssigneeId)], NotificationKinds.WorkOrderAssigned, "info", new() { ["room"] = room }, $"/maintenance/work-orders/{integrationEvent.WorkOrderId}", cancellationToken);
    }
}

/// <summary>
/// M2 conflicts → everyone who may reassign rooms (<c>reservations.assign-room</c>: GM, FDM, REC). Out of order is
/// critical, out of service and lost inventory warnings. Opens the first affected reservation.
/// </summary>
internal sealed class InventoryConflictConsumer(Notifier notifier) : IIntegrationEventHandler<InventoryConflictDetected>
{
    public async Task HandleAsync(InventoryConflictDetected integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId || integrationEvent.AffectedReservationIds.Count == 0)
        {
            return;
        }

        var room = await notifier.RoomNumberAsync(propertyId, integrationEvent.RoomId, cancellationToken);
        var parameters = new Dictionary<string, string>
        {
            ["room"] = room,
            ["reason"] = integrationEvent.Reason,
            ["count"] = integrationEvent.AffectedReservationIds.Count.ToString(CultureInfo.InvariantCulture),
            ["date"] = integrationEvent.Dates.Count > 0 ? integrationEvent.Dates.Min().ToString("O", CultureInfo.InvariantCulture) : string.Empty,
        };
        var severity = integrationEvent.Reason == InventoryConflictDetected.RoomOutOfOrder ? "critical" : "warning";
        await notifier.ToPermissionAsync(
            context, Permissions.Reservations.AssignRoom, NotificationKinds.Conflict, severity, parameters, $"/reservations/{integrationEvent.AffectedReservationIds[0]}", cancellationToken);
    }
}

/// <summary>A room became ready for the guest expected today → everyone who checks guests in.</summary>
internal sealed class RoomReadyConsumer(Notifier notifier) : IIntegrationEventHandler<RoomCleanlinessChanged>
{
    public async Task HandleAsync(RoomCleanlinessChanged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId || !integrationEvent.ReadyForArrival)
        {
            return;
        }

        var room = await notifier.RoomNumberAsync(propertyId, integrationEvent.RoomId, cancellationToken);
        await notifier.ToPermissionAsync(
            context, Permissions.Stays.CheckIn, NotificationKinds.RoomReady, "info", new() { ["room"] = room, ["state"] = integrationEvent.State }, "/front-desk", cancellationToken);
    }
}

/// <summary>
/// Roadmap note 2.7 (a): the work order of a blocked room is completed, but Maintenance never returns the room by itself
/// → the supervisors (<c>rooms.set-ooo</c>) are asked to return it to service.
/// </summary>
internal sealed class WorkOrderCompletedConsumer(Notifier notifier) : IIntegrationEventHandler<WorkOrderCompleted>
{
    public async Task HandleAsync(WorkOrderCompleted integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId || integrationEvent.OpenPeriodId is null)
        {
            return;
        }

        var room = await notifier.RoomNumberAsync(propertyId, integrationEvent.RoomId, cancellationToken);
        await notifier.ToPermissionAsync(context, Permissions.Rooms.SetOutOfOrder, NotificationKinds.ReturnToService, "warning", new() { ["room"] = room }, "/maintenance/rooms", cancellationToken);
    }
}

/// <summary>Roadmap note 2.7 (b): an open-ended out-of-service period lasted the property's threshold → the supervisors.</summary>
internal sealed class OutOfServiceProlongedConsumer(Notifier notifier) : IIntegrationEventHandler<RoomOutOfServiceProlonged>
{
    public async Task HandleAsync(RoomOutOfServiceProlonged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId)
        {
            return;
        }

        var room = await notifier.RoomNumberAsync(propertyId, integrationEvent.RoomId, cancellationToken);
        await notifier.ToPermissionAsync(
            context,
            Permissions.Rooms.SetOutOfOrder,
            NotificationKinds.OutOfServiceProlonged,
            "warning",
            new() { ["room"] = room, ["days"] = integrationEvent.Days.ToString(CultureInfo.InvariantCulture) },
            "/maintenance/rooms",
            cancellationToken);
    }
}
