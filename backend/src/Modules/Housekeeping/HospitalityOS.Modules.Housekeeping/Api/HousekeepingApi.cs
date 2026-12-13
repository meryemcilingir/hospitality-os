using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Housekeeping.Contracts;
using HospitalityOS.Modules.Housekeeping.Infrastructure;
using HospitalityOS.Modules.PropertySetup.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Housekeeping.Api;

/// <summary><see cref="IHousekeepingApi"/> over the module's tables, filtered to the current tenant (T1) and by RLS (T2).</summary>
internal sealed class HousekeepingApi(HousekeepingDbContext db) : IHousekeepingApi
{
    public async Task<RoomCleanlinessState?> GetCleanlinessAsync(PropertyId propertyId, RoomId roomId, CancellationToken cancellationToken) =>
        await db.Rooms.AsNoTracking()
            .Where(room => room.PropertyId == propertyId && room.RoomId == roomId)
            .Select(room => (RoomCleanlinessState?)room.State)
            .SingleOrDefaultAsync(cancellationToken);
}
