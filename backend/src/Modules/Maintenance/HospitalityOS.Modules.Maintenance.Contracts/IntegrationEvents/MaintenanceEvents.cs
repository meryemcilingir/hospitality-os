using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Maintenance.Contracts.IntegrationEvents;

/// <summary>
/// <c>maintenance.work-order-created</c> v1 (domain-events.md). Consumers: Notifications (MTS), Insights.
/// <c>Category</c>: Hvac/Plumbing/Electrical/Furniture/Other; <c>Priority</c>: Low/Normal/High/Urgent.
/// </summary>
public sealed record WorkOrderCreated(Guid WorkOrderId, Guid? RoomId, string Category, string Priority, Guid? SourceRequestId) : IIntegrationEvent
{
    public static string EventType => "maintenance.work-order-created";

    public static int SchemaVersion => 1;
}

/// <summary>
/// <c>maintenance.work-order-completed</c> v1. Consumers: GuestServices (v0.2), Insights, Notifications (return to
/// service?, 2.7). <c>OpenPeriodId</c> (additive, task 2.7): the out-of-order/out-of-service period linked to the work
/// order that is still open — completion never returns the room, so the supervisor is asked.
/// </summary>
public sealed record WorkOrderCompleted(Guid WorkOrderId, Guid? RoomId, Guid? SourceRequestId, Guid? OpenPeriodId = null) : IIntegrationEvent
{
    public static string EventType => "maintenance.work-order-completed";

    public static int SchemaVersion => 1;
}

/// <summary>
/// <c>maintenance.room-operational-status-changed</c> v1: a period started (<c>State</c> <c>OutOfOrder</c>/<c>OutOfService</c>,
/// nights <c>[From, To)</c>, <c>To</c> null = until returned, OOS only) or ended early (<c>InService</c> from <c>From</c>;
/// <c>To</c> is the period's former end). <c>PeriodId</c> identifies the period across both. Consumers: Reservations
/// (M1 inventory, M2 conflicts, M3 assignments, M5), Housekeeping, Insights.
/// </summary>
public sealed record RoomOperationalStatusChanged(
    Guid PeriodId,
    Guid RoomId,
    string State,
    DateOnly From,
    DateOnly? To,
    string Reason,
    Guid? WorkOrderId) : IIntegrationEvent
{
    public static string EventType => "maintenance.room-operational-status-changed";

    public static int SchemaVersion => 1;
}

/// <summary>
/// <c>maintenance.work-order-assigned</c> v1 (task 2.4): a supervisor assigned or reassigned the work order. Consumers:
/// Notifications (assignee).
/// </summary>
public sealed record WorkOrderAssigned(Guid WorkOrderId, Guid? RoomId, Guid AssigneeId) : IIntegrationEvent
{
    public static string EventType => "maintenance.work-order-assigned";

    public static int SchemaVersion => 1;
}

/// <summary>
/// <c>maintenance.room-out-of-service-prolonged</c> v1 (task 2.7, owner 2026-12-13): an open-ended out-of-service
/// period has lasted <c>Days</c> days, at least the property's <c>oosWarningDays</c>. Raised once per period when the
/// business date advances. Consumers: Notifications (supervisors).
/// </summary>
public sealed record RoomOutOfServiceProlonged(Guid PeriodId, Guid RoomId, DateOnly From, int Days) : IIntegrationEvent
{
    public static string EventType => "maintenance.room-out-of-service-prolonged";

    public static int SchemaVersion => 1;
}
