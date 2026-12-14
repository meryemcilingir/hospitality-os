using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.FrontDesk.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Maintenance.Contracts;
using HospitalityOS.Modules.Maintenance.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Maintenance.Domain;
using HospitalityOS.Modules.Maintenance.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Maintenance.Consumers;

/// <summary>Keeps Maintenance's local business date (F8: only forward).</summary>
internal sealed class BusinessDateAdvancedConsumer(MaintenanceDbContext db, IPropertySetupApi setup, IIntegrationEventPublisher publisher, IClock clock)
    : IIntegrationEventHandler<BusinessDateAdvanced>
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

        // Task 2.7 (owner, 2026-12-13): open-ended out of service for the property's oosWarningDays or longer → one
        // warning per period (the flag makes a redelivery or a later date publish nothing).
        var today = integrationEvent.NewBusinessDate;
        var threshold = (await setup.GetSettingsAsync(propertyId, cancellationToken))?.OosWarningDays ?? 7;
        var open = await db.Periods
            .Where(period => period.PropertyId == propertyId && period.State == RoomOperationalState.OutOfService && period.To == null && period.ReturnedAt == null && period.ProlongedWarnedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var period in open.Where(period => period.IsProlonged(today, threshold)))
        {
            period.MarkProlongedWarned(clock.UtcNow);
            await publisher.PublishAsync(new RoomOutOfServiceProlonged(period.Id, period.RoomId.Value, period.From, today.DayNumber - period.From.DayNumber), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
