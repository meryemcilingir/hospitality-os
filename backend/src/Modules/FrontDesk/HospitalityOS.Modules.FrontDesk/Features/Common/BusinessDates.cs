using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.FrontDesk.Domain.BusinessDays;
using HospitalityOS.Modules.FrontDesk.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.FrontDesk.Features.Common;

/// <summary>
/// The property's business day (F8). The first time it is needed it starts at the property's local calendar date
/// (insert-if-missing, safe under concurrency); from then on only the night audit moves it.
/// </summary>
internal sealed class BusinessDates(FrontDeskDbContext db, ITenantContext tenant, IPropertySetupApi setup, IClock clock)
{
    /// <summary>
    /// The business date without writing (queries run read-only): the stored day, or the property's local date when none
    /// was stored yet; <see langword="null"/> without settings.
    /// </summary>
    public async Task<(DateOnly Date, string Status)?> PeekAsync(PropertyId propertyId, CancellationToken cancellationToken)
    {
        var day = await db.BusinessDays.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
        if (day is not null)
        {
            return (day.Date, day.Status.ToString());
        }

        var settings = await setup.GetSettingsAsync(propertyId, cancellationToken);
        return settings is null ? null : (settings.LocalDate(clock.UtcNow), nameof(BusinessDayStatus.Open));
    }

    /// <summary>The tracked business day, or <see langword="null"/> when the property has no settings (no time zone).</summary>
    public async Task<BusinessDay?> CurrentAsync(PropertyId propertyId, CancellationToken cancellationToken)
    {
        var day = await db.BusinessDays.SingleOrDefaultAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
        if (day is not null)
        {
            return day;
        }

        var settings = await setup.GetSettingsAsync(propertyId, cancellationToken);
        if (settings is null)
        {
            return null;
        }

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO frontdesk.business_days (property_id, tenant_id, date, status)
            VALUES ({propertyId.Value}, {tenant.RequireTenantId().Value}, {settings.LocalDate(clock.UtcNow)}, 'Open')
            ON CONFLICT (property_id) DO NOTHING
            """,
            cancellationToken);
        return await db.BusinessDays.SingleAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
    }
}
