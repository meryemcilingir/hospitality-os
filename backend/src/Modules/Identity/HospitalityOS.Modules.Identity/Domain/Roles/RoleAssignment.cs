using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.BuildingBlocks.Time;

namespace HospitalityOS.Modules.Identity.Domain.Roles;

/// <summary>
/// <c>(User, Role, ScopeType, ScopeId)</c> (security-and-authorization.md §2). The role is a system template code until
/// tenants get custom roles (v1.0). Tenant-scoped like <see cref="Memberships.Membership"/>, with the same own-rows
/// read policy (ADR-0013).
/// </summary>
internal sealed class RoleAssignment
{
    public const int RoleCodeMaxLength = 32;

    private RoleAssignment(Guid id, TenantId tenantId, UserId userId, string roleCode, RoleScopeType scopeType, Guid scopeId, DateTimeOffset createdAt)
    {
        Id = id;
        TenantId = tenantId;
        UserId = userId;
        RoleCode = roleCode;
        ScopeType = scopeType;
        ScopeId = scopeId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public UserId UserId { get; private set; }

    public string RoleCode { get; private set; }

    public RoleScopeType ScopeType { get; private set; }

    /// <summary>The tenant id for <see cref="RoleScopeType.Organization"/>, the property id for <see cref="RoleScopeType.Property"/>.</summary>
    public Guid ScopeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static RoleAssignment ForOrganization(TenantId tenantId, UserId userId, string roleCode, IClock clock) =>
        Create(tenantId, userId, roleCode, RoleScopeType.Organization, tenantId.Value, clock);

    public static RoleAssignment ForProperty(TenantId tenantId, PropertyId propertyId, UserId userId, string roleCode, IClock clock) =>
        Create(tenantId, userId, roleCode, RoleScopeType.Property, propertyId.Value, clock);

    /// <summary>Organisation scope covers every property; property scope covers exactly one.</summary>
    public bool Covers(PropertyId? propertyId) =>
        ScopeType == RoleScopeType.Organization || (propertyId is { } property && ScopeId == property.Value);

    private static RoleAssignment Create(TenantId tenantId, UserId userId, string roleCode, RoleScopeType scopeType, Guid scopeId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (SystemRoleTemplates.Find(roleCode) is null)
        {
            throw new ArgumentException($"Unknown role '{roleCode}'.", nameof(roleCode));
        }

        var now = clock.UtcNow;
        return new RoleAssignment(Guid.CreateVersion7(now), tenantId, userId, roleCode, scopeType, scopeId, now);
    }
}
