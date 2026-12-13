using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Maintenance.Contracts;

/// <summary>Operational dimension of a room (ADR-0005), owned by Maintenance (M1–M5).</summary>
public enum RoomOperationalState
{
    InService,
    OutOfOrder,
    OutOfService,
}

/// <summary>
/// Synchronous queries of the operational dimension for decisions that need certainty (ADR-0005): FrontDesk's room
/// readiness at check-in, walk-in and room move (M4). Runs in the caller's unit of work and tenant context (T1, T2).
/// </summary>
public interface IMaintenanceApi
{
    /// <summary>The room's state on <paramref name="businessDate"/> (the caller's business date): the period covering it, else in service.</summary>
    Task<RoomOperationalState> GetOperationalStateAsync(PropertyId propertyId, RoomId roomId, DateOnly businessDate, CancellationToken cancellationToken);
}
