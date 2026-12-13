using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Reservations.Domain.BusinessDates;
using HospitalityOS.Modules.Reservations.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Reservations.Consumers;

/// <summary>Keeps the local copy of the business date (F8: only forward). Idempotent.</summary>
internal sealed class BusinessDateAdvancedConsumer(ReservationsDbContext db) : IIntegrationEventHandler<BusinessDateAdvanced>
{
    public async Task HandleAsync(BusinessDateAdvanced integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is not { } propertyId)
        {
            return;
        }

        var copy = await db.BusinessDates.SingleOrDefaultAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
        if (copy is null)
        {
            db.BusinessDates.Add(BusinessDateCopy.Create(context.TenantId, propertyId, integrationEvent.NewBusinessDate));
        }
        else
        {
            copy.MoveTo(integrationEvent.NewBusinessDate);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
