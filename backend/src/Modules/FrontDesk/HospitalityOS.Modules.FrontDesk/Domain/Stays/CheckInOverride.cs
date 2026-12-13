using HospitalityOS.BuildingBlocks.Auditing;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.PropertySetup.Contracts;

namespace HospitalityOS.Modules.FrontDesk.Domain.Stays;

/// <summary>
/// F1: a check-in into a room that is not clean or inspected, confirmed by the receptionist with a reason. Audited:
/// the insert writes an audit entry with who, when and why.
/// </summary>
[Audited]
internal sealed class CheckInOverride
{
    public const int ReasonMaxLength = 500;

    private CheckInOverride()
    {
        Cleanliness = string.Empty;
        Reason = string.Empty;
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public PropertyId PropertyId { get; private set; }

    public Guid StayId { get; private set; }

    public RoomId RoomId { get; private set; }

    /// <summary>The room's cleanliness at check-in (e.g. <c>Dirty</c>).</summary>
    public string Cleanliness { get; private set; }

    public string Reason { get; private set; }

    public UserId? OverriddenBy { get; private set; }

    public DateTimeOffset OverriddenAt { get; private set; }

    public static CheckInOverride Record(TenantId tenantId, PropertyId propertyId, Guid stayId, RoomId roomId, string cleanliness, string reason, UserId? by, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new CheckInOverride
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            PropertyId = propertyId,
            StayId = stayId,
            RoomId = roomId,
            Cleanliness = cleanliness,
            Reason = reason.Trim(),
            OverriddenBy = by,
            OverriddenAt = now,
        };
    }
}
