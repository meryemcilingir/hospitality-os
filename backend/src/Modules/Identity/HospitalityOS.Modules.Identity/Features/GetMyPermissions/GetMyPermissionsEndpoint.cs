using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Infrastructure.Authorization;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Identity.Features.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HospitalityOS.Modules.Identity.Features.GetMyPermissions;

/// <summary>The caller's effective permissions in the token's tenant and property (frontend-architecture.md §5).</summary>
internal sealed record MyPermissionsResponse(Guid? TenantId, Guid? PropertyId, IReadOnlyList<string> Permissions);

internal static class GetMyPermissionsEndpoint
{
    public const string ExemptionReason =
        "The caller's own permission set (frontend-architecture.md §5): resolved server-side for the token's context, no tenant data.";

    /// <summary>
    /// <c>GET /api/me/permissions</c>: any signed-in user, with or without a tenant; the same resolution the permission
    /// policy uses (platform permissions from the token, tenant permissions under RLS). The UI hides what the user
    /// cannot use; the API stays the enforcement.
    /// </summary>
    public static void Map(IEndpointRouteBuilder me) =>
        me.MapGet(
                "/permissions",
                async (IPermissionResolver resolver, ITenantContext tenant, HttpContext http, CancellationToken cancellationToken) =>
                {
                    SessionHttp.NoStore(http);
                    var permissions = await resolver.GetPermissionsAsync(cancellationToken);
                    return TypedResults.Ok(new MyPermissionsResponse(
                        tenant.TenantId?.Value,
                        tenant.PropertyId?.Value,
                        [.. permissions.Order(StringComparer.Ordinal)]));
                })
            .WithName("GetMyPermissions")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthenticatedWithoutPermission(ExemptionReason);
}
