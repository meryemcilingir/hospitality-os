using HospitalityOS.BuildingBlocks.Time;
using HospitalityOS.Modules.Maintenance.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Maintenance.Features.Common;

/// <summary>The business date Maintenance works with: its local copy of FrontDesk's date, else the property's local date.</summary>
internal sealed class MaintenanceDates(MaintenanceDbContext db, IPropertySetupApi setup, IClock clock)
{
    /// <summary><see langword="null"/> when the property has no settings (no time zone) and no copy yet.</summary>
    public async Task<DateOnly?> TodayAsync(BuildingBlocks.Tenancy.PropertyId propertyId, CancellationToken cancellationToken)
    {
        var copy = await db.BusinessDates.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
        if (copy is not null)
        {
            return copy.Date;
        }

        return (await setup.GetSettingsAsync(propertyId, cancellationToken))?.LocalDate(clock.UtcNow);
    }
}
