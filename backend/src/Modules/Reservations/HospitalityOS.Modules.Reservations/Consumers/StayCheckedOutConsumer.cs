using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Contracts;
using HospitalityOS.Modules.Reservations.Domain.Rates;
using HospitalityOS.Modules.Reservations.Features.Assignments;
using HospitalityOS.Modules.Reservations.Features.Common;
using HospitalityOS.Modules.Reservations.Features.CreateReservation;
using HospitalityOS.Modules.Reservations.Infrastructure;

namespace HospitalityOS.Modules.Reservations.Consumers;

/// <summary>
/// A line's stay checked out (eventual effects of check-out, ADR-0016): the line departs on FrontDesk's business date,
/// its room segment ends there, and the reservation is checked out when every line has. F7: an early departure releases
/// the inventory of the remaining nights so they can be sold again. Idempotent (inbox; a departed line is skipped).
/// </summary>
internal sealed class StayCheckedOutConsumer(ReservationsDbContext db, InventoryConsumption inventory, RoomAssignments assignments, IClock clock)
    : IIntegrationEventHandler<StayCheckedOut>
{
    public async Task HandleAsync(StayCheckedOut integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId)
        {
            return;
        }

        var reservation = await ReservationLoader.LoadAsync(db, new ReservationId(integrationEvent.ReservationId), propertyId, cancellationToken);
        var line = reservation?.Line(integrationEvent.ReservationLineId);
        if (reservation is null || line is null || line.DepartedOn is not null)
        {
            return;
        }

        var businessDate = integrationEvent.BusinessDate;
        if (businessDate < reservation.Departure)
        {
            var remaining = StayPricing.Nights(businessDate, reservation.Departure);
            var release = StayPrice.Demand([(line.RoomTypeId, remaining)]).ToDictionary(pair => pair.Key, pair => -pair.Value);
            var released = await inventory.ApplyAsync(propertyId, release, cancellationToken);
            if (released.IsFailure)
            {
                throw new InvalidOperationException($"Releasing the remaining nights failed: {released.Error}.");
            }
        }

        foreach (var segment in (await assignments.ActiveOfAsync(reservation, cancellationToken)).Where(segment => segment.LineId == line.Id))
        {
            segment.EndOn(businessDate < segment.To ? businessDate : segment.To);
        }

        reservation.CheckOutLine(line.Id, businessDate, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }
}
