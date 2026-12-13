using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Housekeeping.Contracts;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.Housekeeping.Domain;

/// <summary>
/// The cleanliness dimension of one room (ADR-0005, entities.md). H2: Dirty → Cleaning → Clean → Inspected; any state →
/// Dirty. A room without a row is unknown to Housekeeping (no readiness warning).
/// </summary>
internal sealed class RoomCleanliness
{
    private RoomCleanliness()
    {
    }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public RoomId RoomId { get; private set; }

    public RoomCleanlinessState State { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public UserId? UpdatedBy { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c>: two concurrent transitions of one room — the second fails and retries.</summary>
    public uint RowVersion { get; private set; }

    public static RoomCleanliness Create(TenantId tenantId, PropertyId propertyId, RoomId roomId, RoomCleanlinessState state, UserId? by, DateTimeOffset now) =>
        new() { TenantId = tenantId, PropertyId = propertyId, RoomId = roomId, State = state, UpdatedBy = by, UpdatedAt = now };

    /// <summary>Whether H2 allows <see cref="State"/> → <paramref name="target"/>.</summary>
    public static bool IsAllowed(RoomCleanlinessState from, RoomCleanlinessState target) => (from, target) switch
    {
        (_, RoomCleanlinessState.Dirty) => true,
        (RoomCleanlinessState.Dirty, RoomCleanlinessState.Cleaning) => true,
        (RoomCleanlinessState.Cleaning, RoomCleanlinessState.Clean) => true,
        (RoomCleanlinessState.Clean, RoomCleanlinessState.Inspected) => true,
        _ => false,
    };

    /// <summary>Moves to <paramref name="target"/> (H2); returns whether the state changed. Throws on a forbidden transition.</summary>
    public bool MoveTo(RoomCleanlinessState target, UserId? by, DateTimeOffset now)
    {
        if (State == target && target == RoomCleanlinessState.Dirty)
        {
            return false; // already dirty: nothing to announce
        }

        if (!IsAllowed(State, target))
        {
            throw new InvalidOperationException($"Cleanliness cannot change from {State} to {target} (H2).");
        }

        State = target;
        UpdatedBy = by;
        UpdatedAt = now;
        return true;
    }
}
