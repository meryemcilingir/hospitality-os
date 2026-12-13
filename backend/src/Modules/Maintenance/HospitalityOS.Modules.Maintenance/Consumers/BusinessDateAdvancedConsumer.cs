using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Maintenance.Domain;
using HospitalityOS.Modules.Maintenance.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Maintenance.Consumers;

/// <summary>Keeps Maintenance's local business date (F8: only forward).</summary>
internal sealed class BusinessDateAdvancedConsumer(MaintenanceDbContext db) : IIntegrationEventHandler<BusinessDateAdvanced>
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
            db.BusinessDates.Add(MaintenanceBusinessDate.Create(context.TenantId, propertyId, integrationEvent.NewBusinessDate));
        }
        else
        {
            copy.MoveTo(integrationEvent.NewBusinessDate);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
