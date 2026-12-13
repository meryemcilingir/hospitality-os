using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary><c>reservations.reservation-modified</c> v1 (domain-events.md): what changed (R5). Consumers: Guests, Housekeeping, Insights.</summary>
public sealed record ReservationModified(Guid ReservationId, IReadOnlyList<string> Changes) : IIntegrationEvent
{
    public const string Dates = "dates";
    public const string RoomTypes = "roomTypes";
    public const string RatePlans = "ratePlans";
    public const string Occupancy = "occupancy";

    public static string EventType => "reservations.reservation-modified";

    public static int SchemaVersion => 1;
}
