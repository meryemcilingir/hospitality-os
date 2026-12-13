using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary>
/// <c>reservations.inventory-conflict-detected</c> v1 (domain-events.md): reality reduced a room type's sellable
/// inventory below what is already sold or blocked on some dates (R1 violated; M1: the change is applied anyway) and
/// the front desk must resolve it. Consumers: Notifications (FDM), Insights.
/// </summary>
public sealed record InventoryConflictDetected(Guid RoomTypeId, IReadOnlyList<DateOnly> Dates, string Reason, IReadOnlyList<Guid> AffectedReservationIds)
    : IIntegrationEvent
{
    /// <summary>Active rooms of the type were deactivated or moved to another type (task 1.3).</summary>
    public const string PhysicalCountReduced = "PhysicalCountReduced";

    public static string EventType => "reservations.inventory-conflict-detected";

    public static int SchemaVersion => 1;
}
