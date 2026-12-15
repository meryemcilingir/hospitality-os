using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;
using HospitalityOS.Modules.PropertySetup.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.PropertySetup.Api;

/// <summary><see cref="IPropertySetupApi"/> over the module's tables, filtered to the current tenant (T1) and by RLS (T2).</summary>
internal sealed class PropertySetupApi(PropertySetupDbContext db) : IPropertySetupApi
{
    public async Task<PropertySettingsInfo?> GetSettingsAsync(PropertyId propertyId, CancellationToken cancellationToken)
    {
        var settings = await db.Settings.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.PropertyId == propertyId, cancellationToken);
        return settings is null
            ? null
            : new PropertySettingsInfo(
                settings.PropertyId, settings.TimeZoneId, settings.Currency, settings.CheckInTime, settings.CheckOutTime, settings.ReversalLimit.Amount, settings.InspectionRequired, settings.OosWarningDays);
    }

    public async Task<IReadOnlyList<RoomTypeInfo>> GetRoomTypesAsync(PropertyId propertyId, CancellationToken cancellationToken) =>
        await db.RoomTypes.AsNoTracking()
            .Where(type => type.PropertyId == propertyId)
            .OrderBy(type => type.Code)
            .Select(type => new RoomTypeInfo(
                type.Id,
                type.Code,
                type.Name,
                type.BaseOccupancy,
                type.MaxOccupancy,
                db.Rooms.Count(room => room.RoomTypeId == type.Id && room.IsActive)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RoomInfo>> GetRoomsAsync(PropertyId propertyId, CancellationToken cancellationToken)
    {
        var rooms = await (
            from room in db.Rooms.AsNoTracking()
            join floor in db.Floors.AsNoTracking() on room.FloorId equals floor.Id
            where room.PropertyId == propertyId
            select new { room.Id, room.Number, Floor = floor.Number, room.RoomTypeId, room.IsActive })
            .ToListAsync(cancellationToken);
        return rooms
            .OrderBy(room => room.Floor)
            .ThenBy(room => room.Number.Length)
            .ThenBy(room => room.Number, StringComparer.Ordinal)
            .Select(room => new RoomInfo(room.Id, room.Number, room.Floor, room.RoomTypeId, room.IsActive))
            .ToList();
    }
}
