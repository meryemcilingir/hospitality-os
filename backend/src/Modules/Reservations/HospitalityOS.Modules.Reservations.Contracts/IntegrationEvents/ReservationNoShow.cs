using HospitalityOS.BuildingBlocks.Messaging;

namespace HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;

/// <summary><c>reservations.reservation-no-show</c> v1 (F9, F10): the penalty from the snapshot policy, recorded as due. Consumers: Billing (if a folio exists), Insights.</summary>
public sealed record ReservationNoShow(Guid ReservationId, DateOnly BusinessDate, decimal PenaltyAmount, string Currency) : IIntegrationEvent
{
    public static string EventType => "reservations.reservation-no-show";

    public static int SchemaVersion => 1;
}
