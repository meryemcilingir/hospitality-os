using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary><c>reservations.reservation-cancelled</c> v1 (domain-events.md): the penalty recorded as due (R4; 0 inside the free period).</summary>
public sealed record ReservationCancelled(Guid ReservationId, decimal PenaltyAmount, string Currency) : IIntegrationEvent
{
    public static string EventType => "reservations.reservation-cancelled";

    public static int SchemaVersion => 1;
}
