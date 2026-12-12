using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Dispatching;
using HospitalityOS.BuildingBlocks.Security;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Identity.Domain.Roles;
using HospitalityOS.Modules.Identity.Features.GetEffectivePermissions;

namespace HospitalityOS.Modules.Identity.Infrastructure;

/// <summary>
/// <see cref="IPermissionResolver"/>: platform permissions from the token's platform claim, tenant permissions from the
/// database through <see cref="GetEffectivePermissions"/> (its own read-only unit of work, before the endpoint's). Cached
/// for the scope. Not cached across requests yet: a role change is effective with the next request.
/// </summary>
/// <remarks>Call it outside a unit of work (authorization runs before the handler); nested units of work are rejected.</remarks>
internal sealed class PermissionResolver(ICurrentUser currentUser, ITenantContext tenantContext, IDispatcher dispatcher) : IPermissionResolver
{
    private IReadOnlySet<string>? _permissions;

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(CancellationToken cancellationToken)
    {
        if (_permissions is not null)
        {
            return _permissions;
        }

        var permissions = new HashSet<string>(StringComparer.Ordinal);
        if (currentUser.IsPlatformAdmin && SystemRoleTemplates.Find(SystemRoleTemplates.PlatformAdmin) is { } platformAdmin)
        {
            permissions.UnionWith(platformAdmin.Permissions);
        }

        if (currentUser.UserId is { } userId && tenantContext.TenantId is not null)
        {
            var tenantPermissions = await dispatcher.QueryAsync(new GetEffectivePermissions(userId), cancellationToken);
            permissions.UnionWith(tenantPermissions.Value);
        }

        return _permissions = permissions;
    }
}
