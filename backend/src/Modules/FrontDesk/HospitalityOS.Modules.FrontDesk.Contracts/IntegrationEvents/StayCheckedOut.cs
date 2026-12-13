using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;

/// <summary>
/// <c>frontdesk.stay-checked-out</c> v1 (domain-events.md). Consumers: Reservations (reservation checked out; F7 releases the
/// remaining nights of an early departure), Housekeeping (room Dirty + departure task, 2.1), Identity (revoke guest tokens,
/// v0.2), Guests, GuestServices, Insights. <c>BusinessDate</c> is FrontDesk's — consumers never derive it.
/// </summary>
public sealed record StayCheckedOut(
    Guid StayId,
    Guid ReservationId,
    Guid ReservationLineId,
    Guid RoomId,
    DateOnly BusinessDate,
    DateOnly ExpectedDeparture,
    bool Early) : IIntegrationEvent
{
    public static string EventType => "frontdesk.stay-checked-out";

    public static int SchemaVersion => 1;
}
