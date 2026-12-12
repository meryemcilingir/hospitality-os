using HospitalityOS.BuildingBlocks.Authorization;
using HospitalityOS.BuildingBlocks.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Authorization;

/// <summary>The caller's effective permissions (<see cref="IPermissionResolver"/>) contain <see cref="Permission"/>.</summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(string permission)
    {
        if (!Permissions.All.Contains(permission ?? string.Empty))
        {
            throw new ArgumentException(
                $"'{permission}' is not a permission of the catalog (BuildingBlocks.Authorization.Permissions).",
                nameof(permission));
        }

        Permission = permission!;
    }

    public string Permission { get; }

    public override string ToString() => $"Permission {Permission}";
}

/// <summary>Errors of the permission check.</summary>
public static class AuthorizationErrors
{
    public static readonly Error PermissionDenied = Error.Forbidden(
        "auth.permission_denied",
        "You do not have the permission required for this action in the active property.");
}

/// <summary>
/// Succeeds when the resolved permissions contain the required one. Scoped: the resolver reads the request's user,
/// tenant and property and caches its answer for the scope.
/// </summary>
internal sealed class PermissionAuthorizationHandler(IPermissionResolver resolver) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        // Anonymous callers are challenged by the authenticated-user requirement of the same policy; no lookup needed.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        var permissions = await resolver.GetPermissionsAsync(cancellationToken).ConfigureAwait(false);
        if (permissions.Contains(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
