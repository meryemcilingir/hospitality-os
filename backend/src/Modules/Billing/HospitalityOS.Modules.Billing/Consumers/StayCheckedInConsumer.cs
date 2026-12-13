using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.Modules.Billing.Features.Common;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;

namespace HospitalityOS.Modules.Billing.Consumers;

/// <summary>F2: a checked-in stay gets its folio (idempotent: one folio per stay; the inbox skips duplicates).</summary>
internal sealed class StayCheckedInConsumer(Folios folios) : IIntegrationEventHandler<StayCheckedIn>
{
    public async Task HandleAsync(StayCheckedIn integrationEvent, IntegrationEventContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        if (context.PropertyId is { } propertyId)
        {
            await folios.EnsureForStayAsync(propertyId, integrationEvent.StayId, cancellationToken);
        }
    }
}
