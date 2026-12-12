using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.Identity.Domain.Memberships;

/// <summary>
/// A user belongs to a tenant (entities.md: User N—N Tenant). Tenant-scoped (T1, T2); its user may read it without a
/// tenant during sign-in through the <c>own_rows_read</c> policy (ADR-0013).
/// </summary>
internal sealed class Membership
{
    private Membership(Guid id, TenantId tenantId, UserId userId, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        UserId = userId;
        Status = MembershipStatus.Active;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public UserId UserId { get; private set; }

    public MembershipStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Membership Create(TenantId tenantId, UserId userId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var now = clock.UtcNow;
        return new Membership(Guid.CreateVersion7(now), tenantId, userId, now);
    }
}
