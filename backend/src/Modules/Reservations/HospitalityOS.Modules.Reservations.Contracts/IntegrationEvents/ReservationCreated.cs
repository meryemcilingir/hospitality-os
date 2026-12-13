using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary>
/// <c>reservations.reservation-created</c> v1 (domain-events.md). Consumers: Guests (profile from the booking, later),
/// Housekeeping (sequencing), Insights. Carries no personal data: consumers needing the booker query Reservations.
/// </summary>
/// <remarks><c>GuestId</c> is null until the Guests module links profiles; <c>Vip</c> is true for a VIP level above 0.</remarks>
public sealed record ReservationCreated(
    Guid ReservationId,
    string ConfirmationNo,
    DateOnly Arrival,
    DateOnly Departure,
    IReadOnlyList<Guid> RoomTypes,
    Guid? GuestId,
    string Source,
    bool Vip) : IIntegrationEvent
{
    public static string EventType => "reservations.reservation-created";

    public static int SchemaVersion => 1;
}
