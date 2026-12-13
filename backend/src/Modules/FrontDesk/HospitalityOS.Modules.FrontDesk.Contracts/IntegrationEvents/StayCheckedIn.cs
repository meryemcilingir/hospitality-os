using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;

/// <summary>
/// <c>frontdesk.stay-checked-in</c> v1 (domain-events.md). Consumers: Billing (open folio), Identity (guest token, v0.2),
/// Guests, Housekeeping, Insights. <c>GuestIds</c> is empty until the Guests module links profiles.
/// </summary>
public sealed record StayCheckedIn(
    Guid StayId,
    Guid ReservationId,
    Guid ReservationLineId,
    Guid RoomId,
    IReadOnlyList<Guid> GuestIds,
    bool Vip,
    DateOnly BusinessDate,
    DateOnly ExpectedDeparture,
    bool IsWalkIn) : IIntegrationEvent
{
    public static string EventType => "frontdesk.stay-checked-in";

    public static int SchemaVersion => 1;
}
