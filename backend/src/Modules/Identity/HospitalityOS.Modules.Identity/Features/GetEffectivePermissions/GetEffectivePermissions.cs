using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Results;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Identity.Domain.Memberships;
using HospitalityOS.Modules.Identity.Domain.Roles;
using HospitalityOS.Modules.Identity.Infrastructure;
using HospitalityOS.Modules.Platform.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Identity.Features.GetEffectivePermissions;

/// <summary>
/// The permissions of a user in the current tenant and property: the union of the role templates of every assignment
/// that covers them. Tenant-scoped (normal unit of work, RLS on the tenant). Empty when the membership is not active,
/// or when the active property is not an active property of the tenant.
/// </summary>
internal sealed record GetEffectivePermissions(UserId UserId) : IQuery<Result<IReadOnlySet<string>>>;

internal sealed class GetEffectivePermissionsHandler(IdentityDbContext db, ITenantContext tenantContext, IPropertyRegistry properties)
    : IQueryHandler<GetEffectivePermissions, Result<IReadOnlySet<string>>>
{
    private static readonly IReadOnlySet<string> _none = new HashSet<string>(StringComparer.Ordinal);

    public async Task<Result<IReadOnlySet<string>>> HandleAsync(GetEffectivePermissions request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tenantId = tenantContext.RequireTenantId();
        var propertyId = tenantContext.PropertyId;

        var isMember = await db.Memberships.AnyAsync(
            membership => membership.TenantId == tenantId && membership.UserId == request.UserId && membership.Status == MembershipStatus.Active,
            cancellationToken);
        if (!isMember)
        {
            return Result.Success(_none);
        }

        // A pid from another tenant, or of a closed property, grants nothing — not even organisation-level roles.
        if (propertyId is { } property && !await properties.IsActivePropertyAsync(property, cancellationToken))
        {
            return Result.Success(_none);
        }

        var assignments = await db.RoleAssignments
            .Where(assignment => assignment.TenantId == tenantId && assignment.UserId == request.UserId)
            .ToListAsync(cancellationToken);

        IReadOnlySet<string> permissions = assignments
            .Where(assignment => assignment.Covers(propertyId))
            .SelectMany(assignment => SystemRoleTemplates.Find(assignment.RoleCode)?.Permissions ?? Enumerable.Empty<string>())
            .ToHashSet(StringComparer.Ordinal);
        return Result.Success(permissions);
    }
}
