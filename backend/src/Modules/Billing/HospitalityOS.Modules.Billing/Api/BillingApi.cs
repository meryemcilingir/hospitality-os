using HospitalityOS.BuildingBlocks.Messaging;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Billing.Contracts;
using HospitalityOS.Modules.Billing.Contracts.IntegrationEvents;
using HospitalityOS.Modules.Billing.Domain;
using HospitalityOS.Modules.Billing.Features.Common;
using HospitalityOS.Modules.Billing.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Billing.Api;

/// <summary><see cref="IBillingApi"/> in the caller's unit of work (ADR-0016).</summary>
internal sealed class BillingApi(BillingDbContext db, Folios folios, IIntegrationEventPublisher publisher, IClock clock) : IBillingApi
{
    public async Task<Result<ClosedFolioInfo>> CloseFolioForCheckOutAsync(PropertyId propertyId, Guid stayId, CancellationToken cancellationToken)
    {
        var folio = await folios.EnsureForStayAsync(propertyId, stayId, cancellationToken);
        if (folio is null)
        {
            return BillingErrors.PropertyNotConfigured;
        }

        if (!folio.IsOpen)
        {
            return BillingErrors.FolioClosed;
        }

        if (folio.Balance != 0m)
        {
            return BillingErrors.BalanceNotZero;
        }

        folio.Close(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        var charges = await db.Entries.Where(entry => entry.FolioId == folio.Id).ToListAsync(cancellationToken);
        var total = charges.Where(entry => entry.Type == EntryType.Charge || entry.ReversedType == EntryType.Charge).Sum(entry => entry.SignedAmount);
        await publisher.PublishAsync(new FolioClosed(folio.Id, stayId, total, folio.Currency), cancellationToken);
        return new ClosedFolioInfo(folio.Id, total, folio.Currency);
    }
}
