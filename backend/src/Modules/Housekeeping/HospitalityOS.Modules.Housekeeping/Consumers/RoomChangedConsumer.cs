using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.Housekeeping.Contracts;
using HospitalityOS.Modules.Housekeeping.Features.Common;
using HospitalityOS.Modules.Housekeeping.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.PropertySetup.Contracts.IntegrationEvents;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Housekeeping.Consumers;

/// <summary>A new room starts <c>Clean</c> (owner, 2026-12-13); later changes of a known room leave its cleanliness alone.</summary>
internal sealed class RoomChangedConsumer(HousekeepingDbContext db, Cleaning cleaning) : IIntegrationEventHandler<RoomChanged>
{
    public async Task HandleAsync(RoomChanged integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        var roomId = new RoomId(integrationEvent.RoomId);
        if (context.PropertyId is not { } propertyId || await db.Rooms.AnyAsync(room => room.RoomId == roomId, cancellationToken))
        {
            return;
        }

        await cleaning.SetAsync(propertyId, roomId, RoomCleanlinessState.Clean, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
