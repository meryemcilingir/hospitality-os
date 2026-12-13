using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Housekeeping.Contracts;
using HospitalityOS.Modules.Maintenance.Contracts;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.FrontDesk.Features.Common;

/// <summary>Operational dimension of a room (ADR-0005, owned by Maintenance).</summary>
internal enum OperationalState
{
    InService,
    OutOfOrder,
    OutOfService,
}

/// <summary>Cleanliness dimension of a room (ADR-0005, owned by Housekeeping); <see cref="Unknown"/> while no data exists.</summary>
internal enum CleanlinessState
{
    Unknown,
    Dirty,
    Cleaning,
    Clean,
    Inspected,
}

/// <summary>What check-in needs to know of a room's other dimensions.</summary>
internal sealed record RoomReadinessInfo(OperationalState Operational, CleanlinessState Cleanliness)
{
    /// <summary>F1: a room that is neither clean nor inspected needs a confirmed override.</summary>
    public bool NeedsCleaningOverride => Cleanliness is CleanlinessState.Dirty or CleanlinessState.Cleaning;
}

/// <summary>
/// Port to the owners of the operational (Maintenance) and cleanliness (Housekeeping) dimensions, which decisions that
/// need certainty query synchronously (ADR-0005, M4, F1). <see cref="ModuleRoomReadiness"/> asks the modules; module
/// tests replace the port with a fake.
/// </summary>
internal interface IRoomReadiness
{
    Task<RoomReadinessInfo> GetAsync(PropertyId propertyId, RoomId roomId, DateOnly businessDate, CancellationToken cancellationToken);
}

/// <summary>
/// Sync queries FrontDesk → Housekeeping (cleanliness, task 2.1) and FrontDesk → Maintenance (operational state on the
/// business date, task 2.3; modules.md §3), in the caller's unit of work. A room Housekeeping does not know yet is
/// <see cref="CleanlinessState.Unknown"/> (no warning).
/// </summary>
internal sealed class ModuleRoomReadiness(IHousekeepingApi housekeeping, IMaintenanceApi maintenance) : IRoomReadiness
{
    public async Task<RoomReadinessInfo> GetAsync(PropertyId propertyId, RoomId roomId, DateOnly businessDate, CancellationToken cancellationToken)
    {
        var operational = await maintenance.GetOperationalStateAsync(propertyId, roomId, businessDate, cancellationToken) switch
        {
            RoomOperationalState.OutOfOrder => OperationalState.OutOfOrder,
            RoomOperationalState.OutOfService => OperationalState.OutOfService,
            _ => OperationalState.InService,
        };
        var cleanliness = await housekeeping.GetCleanlinessAsync(propertyId, roomId, cancellationToken) switch
        {
            RoomCleanlinessState.Dirty => CleanlinessState.Dirty,
            RoomCleanlinessState.Cleaning => CleanlinessState.Cleaning,
            RoomCleanlinessState.Clean => CleanlinessState.Clean,
            RoomCleanlinessState.Inspected => CleanlinessState.Inspected,
            _ => CleanlinessState.Unknown,
        };
        return new RoomReadinessInfo(operational, cleanliness);
    }
}
