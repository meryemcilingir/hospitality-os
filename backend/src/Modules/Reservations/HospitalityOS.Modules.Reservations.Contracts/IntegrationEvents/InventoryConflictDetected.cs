using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary>
/// <c>reservations.inventory-conflict-detected</c> v1 (domain-events.md): reality reduced a room type's sellable
/// inventory below what is already sold or blocked on some dates (R1 violated; M1: the change is applied anyway) and
/// the front desk must resolve it, or active assignments of a room that went out of order/service (M2). Consumers:
/// Notifications (FDM), Insights. <c>RoomId</c> (additive): the room of an M2 conflict.
/// </summary>
public sealed record InventoryConflictDetected(
    Guid RoomTypeId,
    IReadOnlyList<DateOnly> Dates,
    string Reason,
    IReadOnlyList<Guid> AffectedReservationIds,
    Guid? RoomId = null)
    : IIntegrationEvent
{
    /// <summary>Active rooms of the type were deactivated or moved to another type (task 1.3).</summary>
    public const string PhysicalCountReduced = "PhysicalCountReduced";

    /// <summary>M1/M2 (critical): a room went out of order; <c>RoomId</c> is set, <c>Dates</c> are the nights that broke R1 or hold an assignment of the room.</summary>
    public const string RoomOutOfOrder = "RoomOutOfOrder";

    /// <summary>M2 (warning, owner 2026-12-13): a room went out of service; assignments of the room in the period cannot check in (M4).</summary>
    public const string RoomOutOfService = "RoomOutOfService";

    public static string EventType => "reservations.inventory-conflict-detected";

    public static int SchemaVersion => 1;
}
