using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Housekeeping.Domain;
using HospitalityOS.Modules.Housekeeping.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.Reservations.Contracts.IntegrationEvents;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Housekeeping.Consumers;

// Local copy of the rooms that expect a guest (task 2.2): the arrival priority of the task lists and "ready for the
// arrival" on cleanliness changes. Idempotent: the inbox skips redeliveries and every change is an upsert to the event's state.

/// <summary>A line's room before check-in, with the ETA. Lines already in house are not arrivals.</summary>
internal sealed class RoomAssignedConsumer(HousekeepingDbContext db) : IIntegrationEventHandler<RoomAssigned>
{
    public async Task HandleAsync(RoomAssigned integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId)
        {
            return;
        }

        var arrival = await db.Arrivals.SingleOrDefaultAsync(row => row.LineId == integrationEvent.LineId, cancellationToken);
        if (arrival is null)
        {
            arrival = ExpectedArrival.Create(context.TenantId, propertyId, integrationEvent.LineId);
            db.Arrivals.Add(arrival);
        }

        arrival.Hold(new RoomId(integrationEvent.RoomId), integrationEvent.From, integrationEvent.To, integrationEvent.ExpectedArrivalTime);
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Only the segment still recorded: a later <c>room-assigned</c> of the line may already have replaced it.</summary>
internal sealed class RoomUnassignedConsumer(HousekeepingDbContext db) : IIntegrationEventHandler<RoomUnassigned>
{
    public async Task HandleAsync(RoomUnassigned integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var room = new RoomId(integrationEvent.RoomId);
        await db.Arrivals
            .Where(row => row.LineId == integrationEvent.LineId && row.RoomId == room && row.From == integrationEvent.From)
            .ExecuteDeleteAsync(cancellationToken);
    }
}

/// <summary>Checked in: the line is no longer an arrival — a tombstone, so a late <c>room-assigned</c> cannot revive it.</summary>
internal sealed class ArrivalCheckedInConsumer(HousekeepingDbContext db) : IIntegrationEventHandler<StayCheckedIn>
{
    public async Task HandleAsync(StayCheckedIn integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId)
        {
            return;
        }

        var arrival = await db.Arrivals.SingleOrDefaultAsync(row => row.LineId == integrationEvent.ReservationLineId, cancellationToken);
        if (arrival is null)
        {
            arrival = ExpectedArrival.Create(context.TenantId, propertyId, integrationEvent.ReservationLineId);
            db.Arrivals.Add(arrival);
        }

        arrival.MarkCheckedIn(new RoomId(integrationEvent.RoomId), integrationEvent.BusinessDate);
        await db.SaveChangesAsync(cancellationToken);
    }
}
