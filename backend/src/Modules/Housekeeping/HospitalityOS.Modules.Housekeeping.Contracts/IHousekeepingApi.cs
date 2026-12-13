using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Housekeeping.Contracts;

/// <summary>Cleanliness dimension of a room (ADR-0005), owned by Housekeeping (H2).</summary>
public enum RoomCleanlinessState
{
    Dirty,
    Cleaning,
    Clean,
    Inspected,
}

/// <summary>
/// Synchronous queries of the cleanliness dimension for decisions that need certainty (ADR-0005): FrontDesk's room
/// readiness at check-in, walk-in and room move (F1). Runs in the caller's unit of work and tenant context (T1, T2).
/// </summary>
public interface IHousekeepingApi
{
    /// <summary>The room's cleanliness, or <see langword="null"/> when Housekeeping has no record of the room yet.</summary>
    Task<RoomCleanlinessState?> GetCleanlinessAsync(PropertyId propertyId, RoomId roomId, CancellationToken cancellationToken);
}
