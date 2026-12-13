using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Maintenance.Contracts;
using HospitalityOS.Modules.Maintenance.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Maintenance.Api;

/// <summary><see cref="IMaintenanceApi"/> over the module's tables, filtered to the current tenant (T1) and by RLS (T2).</summary>
internal sealed class MaintenanceApi(MaintenanceDbContext db) : IMaintenanceApi
{
    public async Task<RoomOperationalState> GetOperationalStateAsync(PropertyId propertyId, RoomId roomId, DateOnly businessDate, CancellationToken cancellationToken) =>
        await db.Periods.AsNoTracking()
            .Where(period => period.PropertyId == propertyId && period.RoomId == roomId && period.From <= businessDate && (period.To == null || businessDate < period.To))
            .Select(period => (RoomOperationalState?)period.State)
            .FirstOrDefaultAsync(cancellationToken) ?? RoomOperationalState.InService;
}
