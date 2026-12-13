using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Reservations.Features.Common;

/// <summary>The property a Reservations feature works on: the session's property and its settings.</summary>
internal sealed record PropertyScope(TenantId TenantId, PropertyId PropertyId, PropertySettingsInfo Settings, DateOnly Today)
{
    /// <summary>
    /// The selected property (403 <c>tenant.property_context_missing</c> without one) with its settings (422
    /// <c>reservations.property_not_configured</c> before they exist). <see cref="Today"/> is the property's local calendar
    /// date until the first night audit, then the local copy of FrontDesk's business date (<c>business-date-advanced</c>);
    /// Reservations cannot call FrontDesk (modules.md §3). FrontDesk-initiated operations pass the date instead.
    /// </summary>
    public static async Task<Result<PropertyScope>> LoadAsync(
        ITenantContext tenant,
        IPropertySetupApi setup,
        IClock clock,
        CancellationToken cancellationToken,
        Infrastructure.ReservationsDbContext? db = null)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(clock);
        if (tenant.PropertyId is not { } propertyId)
        {
            return TenancyErrors.PropertyContextMissing;
        }

        var settings = await setup.GetSettingsAsync(propertyId, cancellationToken);
        if (settings is null)
        {
            return ReservationsErrors.PropertyNotConfigured;
        }

        var copy = db is null ? null : await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleOrDefaultAsync(
            db.BusinessDates.Where(candidate => candidate.PropertyId == propertyId), cancellationToken);
        return new PropertyScope(tenant.RequireTenantId(), propertyId, settings, copy?.Date ?? settings.LocalDate(clock.UtcNow));
    }
}
