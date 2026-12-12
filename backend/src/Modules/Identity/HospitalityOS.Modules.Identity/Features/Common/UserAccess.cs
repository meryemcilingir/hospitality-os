using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Identity.Domain.Memberships;
using HospitalityOS.Modules.Identity.Domain.Roles;
using HospitalityOS.Modules.Identity.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Identity.Features.Common;

/// <summary>
/// A user's active memberships and role assignments across tenants. Readable only in a tenant-less unit of work after
/// <c>DbSession.ActAsUserAsync</c> for that very user (own-rows policy, ADR-0013); anywhere else RLS returns nothing.
/// </summary>
internal sealed record UserAccess(IReadOnlySet<TenantId> ActiveTenants, IReadOnlyList<RoleAssignment> Assignments)
{
    public static async Task<UserAccess> LoadAsync(IdentityDbContext db, UserId userId, CancellationToken cancellationToken)
    {
        var tenants = (await db.Memberships
            .Where(membership => membership.UserId == userId && membership.Status == MembershipStatus.Active)
            .Select(membership => membership.TenantId)
            .ToListAsync(cancellationToken)).ToHashSet();

        var assignments = (await db.RoleAssignments
            .Where(assignment => assignment.UserId == userId)
            .ToListAsync(cancellationToken))
            .Where(assignment => tenants.Contains(assignment.TenantId))
            .OrderBy(assignment => assignment.TenantId.Value)
            .ThenBy(assignment => assignment.ScopeType)
            .ThenBy(assignment => assignment.RoleCode, StringComparer.Ordinal)
            .ToList();

        return new UserAccess(tenants, assignments);
    }

    /// <summary>
    /// The context a fresh login starts in: the tenant when there is exactly one, and the property when the user holds
    /// property-scoped roles for exactly one property there. Anything else is chosen with property selection.
    /// </summary>
    public (TenantId? Tenant, PropertyId? Property) DefaultSelection()
    {
        if (ActiveTenants.Count != 1)
        {
            return (null, null);
        }

        var tenant = ActiveTenants.Single();
        var properties = Assignments
            .Where(assignment => assignment.TenantId == tenant && assignment.ScopeType == RoleScopeType.Property)
            .Select(assignment => assignment.ScopeId)
            .Distinct()
            .ToList();

        return (tenant, properties.Count == 1 ? new PropertyId(properties[0]) : null);
    }

    /// <summary>Whether the user may work in the tenant (active membership) and, if given, in the property (a covering role).</summary>
    public bool Allows(TenantId tenant, PropertyId? property) =>
        ActiveTenants.Contains(tenant)
        && (property is null || Assignments.Any(assignment => assignment.TenantId == tenant && assignment.Covers(property)));

    /// <summary>Tenants where the user holds an organisation-level role, which covers every property of the tenant.</summary>
    public IReadOnlyCollection<TenantId> OrganizationTenants() =>
        [.. Assignments.Where(assignment => assignment.ScopeType == RoleScopeType.Organization).Select(assignment => assignment.TenantId).Distinct()];

    /// <summary>Properties named by the user's property-level roles.</summary>
    public IReadOnlyCollection<PropertyId> AssignedProperties() =>
        [.. Assignments.Where(assignment => assignment.ScopeType == RoleScopeType.Property).Select(assignment => new PropertyId(assignment.ScopeId)).Distinct()];

    public IReadOnlyList<SessionRoleAssignment> Describe() =>
        [.. Assignments.Select(assignment => new SessionRoleAssignment(
            assignment.TenantId.Value, assignment.RoleCode, assignment.ScopeType.ToString(), assignment.ScopeId))];
}
