using HospitalityOS.BuildingBlocks.Tenancy;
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
/// need certainty query synchronously (ADR-0005, M4, F1). Those modules arrive in phase 2 (tasks 2.1, 2.3) together with
/// the sync dependencies FrontDesk → Housekeeping/Maintenance (modules.md §3); until then
/// <see cref="NoRoomReadinessData"/> answers. The check logic is tested now with a fake implementation (owner, 2026-12-13).
/// </summary>
internal interface IRoomReadiness
{
    Task<RoomReadinessInfo> GetAsync(PropertyId propertyId, RoomId roomId, CancellationToken cancellationToken);
}

/// <summary>No Maintenance or Housekeeping yet: every room is in service with unknown cleanliness (no block, no warning).</summary>
internal sealed class NoRoomReadinessData : IRoomReadiness
{
    public Task<RoomReadinessInfo> GetAsync(PropertyId propertyId, RoomId roomId, CancellationToken cancellationToken) =>
        Task.FromResult(new RoomReadinessInfo(OperationalState.InService, CleanlinessState.Unknown));
}
